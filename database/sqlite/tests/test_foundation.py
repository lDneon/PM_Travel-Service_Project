import hashlib
from decimal import Decimal, localcontext
from pathlib import Path
import re
import sqlite3
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from foundation import (ROOT, SOURCE, COUNTS, connect, initialize, apply_atomic,
                        row_counts, usd_to_cents, converted_seed, verify_sources)


class FoundationTests(unittest.TestCase):
    def setUp(self):
        self.db = connect()
        initialize(self.db)

    def tearDown(self):
        self.db.close()

    def reject(self, sql, args=()):
        self.db.execute('SAVEPOINT negative_case')
        try:
            with self.assertRaises(sqlite3.IntegrityError):
                self.db.execute(sql, args)
        finally:
            self.db.execute('ROLLBACK TO negative_case')
            self.db.execute('RELEASE negative_case')

    def current(self):
        cur = self.db.execute((ROOT / '04_current_fares.sql').read_text())
        return [dict(zip([d[0] for d in cur.description], row)) for row in cur]

    def test_source_manifest_and_seed_conversion(self):
        verify_sources()
        self.assertEqual((ROOT / '03_seed.sql').read_text(), converted_seed())
        self.assertEqual(len((SOURCE / 'SHA256SUMS').read_text().splitlines()), 7)

    def test_complete_schema_and_seed_counts(self):
        tables = {r[0] for r in self.db.execute("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'")}
        self.assertEqual(tables, set(COUNTS))
        self.assertEqual(row_counts(self.db), COUNTS)
        self.assertEqual(sum(COUNTS.values()), 84)
        self.assertEqual(self.db.execute('PRAGMA integrity_check').fetchall(), [('ok',)])
        self.assertEqual(self.db.execute('PRAGMA foreign_key_check').fetchall(), [])
        columns = {r[1] for r in self.db.execute('PRAGMA table_info(FlightPrice)')}
        self.assertIn('PriceID', columns)
        self.assertIn('PriceUsdCents', columns)
        self.assertNotIn('FlightPriceID', columns)
        self.assertNotIn('PriceUsd', columns)

    def test_every_supplied_seed_value_reconciles(self):
        # Independent read-only oracle: evaluate original VALUES/SELECT expressions
        # against migrated reference IDs, then compare every explicitly supplied field.
        raw = (SOURCE / 'SampleDataTest.sql').read_text()
        pattern = r'INSERT INTO (\w+)\s*\(([^)]+)\)\s*(VALUES|SELECT)\s*(.*?);'
        seen = {}
        for match in re.finditer(pattern, raw, re.S):
            table, columns, kind, expression = match.groups()
            cols = [c.strip() for c in columns.split(',')]
            seen[table] = seen.get(table, 0) + 1
            query = 'SELECT ' + (expression.strip()[1:-1] if kind == 'VALUES' else expression)
            # Original decimal literals are evaluated as text to avoid a float oracle.
            query = re.sub(r"'(?:''|[^'])*'|(?<![\w.])\d+\.\d+(?![\w.])",
                           lambda m: "'" + m[0] + "'" if re.fullmatch(r'\d+\.\d+', m[0]) else m[0], query)
            expected = self.db.execute(query).fetchall()
            self.assertEqual(len(expected), 1, table)
            converted = list(expected[0])
            for i, col in enumerate(cols):
                if col in ('PriceUsd', 'MaxBudgetUsd', 'MaxPriceUsd'):
                    cols[i] += 'Cents'
                    converted[i] = None if converted[i] is None else int(Decimal(converted[i]) * Decimal('100'))
            pk = next(row[1] for row in self.db.execute('PRAGMA table_info(' + table + ')') if row[5])
            actual = self.db.execute('SELECT ' + ','.join(cols) + ' FROM ' + table + ' WHERE ' + pk + '=?', (seen[table],)).fetchone()
            self.assertEqual(actual, tuple(converted), (table, seen[table]))
        self.assertEqual(seen, {k: v for k, v in COUNTS.items() if v})

    def test_exact_money_conversion(self):
        for value, expected in [('0.01', 1), ('19.99', 1999), ('99999999.99', 9999999999), (None, None), (Decimal('1.25'), 125)]:
            with self.subTest(value=value): self.assertEqual(usd_to_cents(value), expected)
        for value in ['0', '-1', '0.001', '1.001', '100000000', 'NaN', 'Infinity', 'bad', 1.25, True]:
            with self.subTest(value=value), self.assertRaises(ValueError): usd_to_cents(value)

    def test_money_conversion_ignores_decimal_context_rounding(self):
        with localcontext() as context:
            context.prec = 3
            self.assertEqual(usd_to_cents('99999999.99'), 9999999999)
            with self.assertRaises(ValueError):
                usd_to_cents('1.0000000000000000000000000000000000000001')

    def test_money_storage_boundaries_all_columns(self):
        for table, column in [('FlightPrice','PriceUsdCents'),('UserPreference','MaxBudgetUsdCents'),('SavedSearch','MaxPriceUsdCents')]:
            for bad in [0,-1,10000000000,1.5,'bad']:
                with self.subTest(table=table,bad=bad): self.reject(f'UPDATE {table} SET {column}=?', (bad,))
            for good in [1,9999999999]:
                self.db.execute(f'UPDATE {table} SET {column}=?',(good,))
                self.assertEqual(self.db.execute(f'SELECT DISTINCT typeof({column}) FROM {table}').fetchall(), [('integer',)])
        self.reject('UPDATE FlightPrice SET PriceUsdCents=NULL')
        for table,col in [('UserPreference','MaxBudgetUsdCents'),('SavedSearch','MaxPriceUsdCents')]:
            self.db.execute(f'UPDATE {table} SET {col}=NULL')

    def test_max_stops(self):
        for good in [None,0,4]: self.db.execute('UPDATE UserPreference SET MaxStops=?',(good,))
        for bad in [-1,5,1.5,'bad']:
            with self.subTest(value=bad): self.reject('UPDATE UserPreference SET MaxStops=?',(bad,))

    def test_email_canonicalization_and_ascii_uniqueness(self):
        self.db.execute("INSERT INTO AppUser(FullName,Email) VALUES ('Display','test@example.com')")
        self.reject("INSERT INTO AppUser(FullName,Email) VALUES ('Other','test@example.com')")
        self.reject("INSERT INTO AppUser(FullName,Email) VALUES ('Other','TEST@example.com')")
        self.assertEqual(self.db.execute("SELECT count(*) FROM AppUser WHERE Email='TEST@EXAMPLE.COM'").fetchone()[0],1)
        for email in ['tést@example.com','tÉst@example.com']:
            self.db.execute('INSERT INTO AppUser(FullName,Email) VALUES (?,?)',('Accent',email))
        self.assertEqual(self.db.execute("SELECT count(*) FROM AppUser WHERE Email='tést@example.com'").fetchone()[0],1)
        self.reject("UPDATE AppUser SET Email='TEST@EXAMPLE.COM' WHERE Email='test@example.com'")

    def test_airline_names_preserve_display_and_ascii_uniqueness(self):
        self.db.execute("INSERT INTO Airline(IataCode,AirlineName) VALUES ('X1','Test Air')")
        self.assertEqual(self.db.execute("SELECT AirlineName FROM Airline WHERE AirlineName='test air'").fetchone()[0], 'Test Air')
        self.reject("INSERT INTO Airline(IataCode,AirlineName) VALUES ('X2','tEST aIR')")
        for code,name in [('X2','Tést Air'),('X3','TÉst Air')]:
            self.db.execute('INSERT INTO Airline(IataCode,AirlineName) VALUES (?,?)',(code,name))
        self.reject("UPDATE Airline SET AirlineName='QANTAS' WHERE IataCode='X1'")

    def test_canonical_whitespace_rejected_insert_and_update(self):
        for space in [' ','\t','\n','\r','\u00a0','\u2003']:
            for side in [0,1]:
                with self.subTest(space=repr(space),side=side):
                    decorate=lambda value: space+value if side==0 else value+space
                    self.reject('INSERT INTO AppUser(FullName,Email) VALUES (?,?)',('Name',decorate('new@example.com')))
                    self.reject('UPDATE AppUser SET Email=? WHERE UserID=1',(decorate('new@example.com'),))
                    self.reject('INSERT INTO Airline(IataCode,AirlineName) VALUES (?,?)',('X1',decorate('New Airline')))
                    self.reject('UPDATE Airline SET AirlineName=? WHERE AirlineID=1',(decorate('New Airline'),))
        for table,col in [('Airline','AirlineName'),('AppUser','Email')]: self.reject(f"UPDATE {table} SET {col}=''")

    def test_iata_canonical_length_case_and_accents(self):
        for table,length in [('Airline',2),('Airport',3)]:
            col='IataCode'
            for bad in ['', 'X'*(length-1), 'X'*(length+1), 'a'*length, 'É'*length, ' '+ 'X'*(length-1), 'X'*(length-1)+' ', 'X\x00']:
                with self.subTest(table=table,value=bad): self.reject(f'UPDATE {table} SET {col}=?', (bad,))
        self.db.execute("INSERT INTO Airline(IataCode,AirlineName) VALUES ('Z9','New airline')")
        self.assertEqual(self.db.execute("SELECT count(*) FROM Airline WHERE IataCode='z9'").fetchone()[0],1)
        self.reject("INSERT INTO Airline(IataCode,AirlineName) VALUES ('Z9','Other name')")
        self.db.execute("INSERT INTO Airport(IataCode,AirportName,CityID) VALUES ('ZZZ','New',1)")
        self.assertEqual(self.db.execute("SELECT count(*) FROM Airport WHERE IataCode='zzz'").fetchone()[0],1)
        self.reject("INSERT INTO Airport(IataCode,AirportName,CityID) VALUES ('ZZZ','Other',1)")

    def test_descriptive_text_binary_and_unchanged(self):
        for name in ['Town','town','Tówn',' Town ']:
            self.db.execute('INSERT INTO City(CityName,StateRegion,Country) VALUES (?,?,?)',(name,'State','Country'))
        for name in ['Town','town','Tówn',' Town ']:
            self.assertEqual(self.db.execute('SELECT CityName FROM City WHERE CityName=?',(name,)).fetchone(),(name,))
        self.reject("INSERT INTO City(CityName,StateRegion,Country) VALUES ('Town','State','Country')")

    def test_nullability_and_string_lengths(self):
        for table in COUNTS:
            if table=='PreferredAirline': continue
            for _,name,typ,notnull,default,pk in self.db.execute('PRAGMA table_info('+table+')').fetchall():
                if notnull and not pk:
                    with self.subTest(table=table,column=name): self.reject(f'UPDATE {table} SET {name}=NULL')
        for table,col,length in [('City','CityName',100),('Airport','AirportName',120),('HolidayDestination','Description',500),('AppUser','FullName',100)]:
            self.reject(f'UPDATE {table} SET {col}=?',('x'*(length+1),))
        self.db.execute("UPDATE HolidayDestination SET Description='  Preserve descriptive spaces  ' WHERE DestinationID=1")
        self.assertEqual(self.db.execute('SELECT Description FROM HolidayDestination WHERE DestinationID=1').fetchone()[0],'  Preserve descriptive spaces  ')

    def test_dates_and_utc_defaults(self):
        for bad in ['2026-02-30','2025-02-29','2026-13-01','2026-1-01','0000-01-01','not-a-date']:
            self.reject('UPDATE Flight SET FlightDate=?',(bad,))
        self.db.execute("UPDATE Flight SET FlightDate='2028-02-29'")
        for bad in ['2026-02-30 00:00:00','2026-12-20 24:00:00','2026-12-20T00:00:00Z','2026-12-20 00:00:00.1','garbage']:
            self.reject('UPDATE FlightPrice SET CapturedAt=?',(bad,))
        self.assertRegex(self.db.execute('SELECT CreatedAt FROM Flight LIMIT 1').fetchone()[0],r'^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$')
        self.assertEqual(self.db.execute("SELECT count(*) FROM Flight WHERE abs(julianday(CreatedAt)-julianday('now')) > 1.0/1440").fetchone()[0],0)
        self.reject("UPDATE HolidayDate SET EndDate='2000-01-01'")
        self.reject("UPDATE SavedSearch SET ReturnDate='2000-01-01'")
        self.reject('UPDATE FlightSegment SET ArrivalTime=DepartureTime')

    def test_domains_and_integer_bounds(self):
        for sql in ["UPDATE HolidayDate SET Region='XX'", "UPDATE FlightPrice SET CabinClass='Other'", "UPDATE FlightChange SET ChangeType='Other'", 'UPDATE AirportConnection SET DistanceKm=0', 'UPDATE AirportConnection SET TypicalDurationMin=0', 'UPDATE AirportConnection SET DestinationAirportID=OriginAirportID', 'UPDATE FlightSegment SET ArrivalAirportID=DepartureAirportID', 'UPDATE FlightSegment SET SegmentOrder=0', 'UPDATE FlightSegment SET SegmentOrder=256', 'UPDATE AppUser SET IsActive=2', 'UPDATE UserPreference SET FlexibleDates=-1', 'UPDATE AirportConnection SET DistanceKm=2147483648']:
            with self.subTest(sql=sql): self.reject(sql)

    def test_all_foreign_keys_reject_orphans(self):
        self.db.execute('INSERT INTO PreferredAirline VALUES (1,1)')
        total=0
        for table in COUNTS:
            for fk in self.db.execute('PRAGMA foreign_key_list('+table+')').fetchall():
                with self.subTest(table=table,column=fk[3]):
                    self.reject(f'UPDATE {table} SET {fk[3]}=2147483647')
                    total+=1
        self.assertEqual(total,18)

    def test_all_delete_actions_in_isolated_relationships(self):
        # Reconstruct only a child and its ancestors so other dependents cannot mask
        # a missing RESTRICT/NO ACTION rule. Includes restored bridge fixture.
        self.db.execute('INSERT INTO PreferredAirline VALUES (1,1)')
        checked=0
        for table in COUNTS:
            for fk in self.db.execute('PRAGMA foreign_key_list('+table+')').fetchall():
                with self.subTest(table=table,column=fk[3],action=fk[6]):
                    c=connect()
                    try:
                        apply_atomic(c,[(ROOT/'01_schema.sql').read_text()])
                        def copy_row(t,where,args):
                            cursor=self.db.execute('SELECT * FROM '+t+' WHERE '+where,args)
                            row=cursor.fetchone(); names=[d[0] for d in cursor.description]
                            values=dict(zip(names,row))
                            for parent in self.db.execute('PRAGMA foreign_key_list('+t+')'):
                                if values[parent[3]] is not None:
                                    copy_row(parent[2],parent[4]+'=?',(values[parent[3]],))
                            c.execute('INSERT OR IGNORE INTO '+t+' VALUES ('+','.join('?' for _ in row)+')',row)
                            return values
                        child=copy_row(table,'1=1',())
                        sql='DELETE FROM '+fk[2]+' WHERE '+fk[4]+'=?'
                        if fk[6]=='NO ACTION':
                            with self.assertRaises(sqlite3.IntegrityError): c.execute(sql,(child[fk[3]],))
                        else:
                            c.execute(sql,(child[fk[3]],))
                            if fk[6]=='CASCADE': self.assertEqual(c.execute('SELECT count(*) FROM '+table).fetchone()[0],0)
                            elif fk[6]=='SET NULL': self.assertIsNone(c.execute('SELECT '+fk[3]+' FROM '+table).fetchone()[0])
                            else: self.fail('Unexpected FK action')
                        self.assertEqual(c.execute('PRAGMA foreign_key_check').fetchall(),[])
                        checked+=1
                    finally:c.close()
        self.assertEqual(checked,18)

    def test_bridge_composite_key_and_nulls(self):
        self.db.execute('INSERT INTO PreferredAirline VALUES (1,1)')
        self.db.execute('INSERT INTO PreferredAirline VALUES (1,2)')
        self.db.execute('INSERT INTO PreferredAirline VALUES (2,1)')
        for args in [(1,1),(None,1),(1,None),(999,1),(1,999)]:
            self.reject('INSERT INTO PreferredAirline VALUES (?,?)',args)

    def test_source_unique_constraints(self):
        cases=["UPDATE Airport SET IataCode='SYD' WHERE AirportID=2", 'UPDATE HolidayDestination SET CityID=4 WHERE DestinationID=2', 'UPDATE UserPreference SET UserID=1 WHERE PreferenceID=2', 'UPDATE FlightSegment SET SegmentOrder=1 WHERE FlightID=4 AND SegmentOrder=2', "INSERT INTO Flight(AirlineID,FlightNumber,FlightDate) VALUES (1,'11','2026-12-20')", "INSERT INTO HolidayDate(HolidayName,Region,StartDate,EndDate) VALUES ('US Thanksgiving 2026','US','2026-11-26','2026-11-29')", 'INSERT INTO AirportConnection(OriginAirportID,DestinationAirportID,DistanceKm,TypicalDurationMin) VALUES (1,4,1,1)']
        for sql in cases:
            with self.subTest(sql=sql):self.reject(sql)

    def test_external_ref_partial_uniqueness(self):
        self.assertEqual(self.db.execute('SELECT count(*) FROM Flight WHERE ExternalRef IS NULL').fetchone()[0],6)
        self.db.execute("UPDATE Flight SET ExternalRef='REF' WHERE FlightID=1")
        self.reject("UPDATE Flight SET ExternalRef='REF' WHERE FlightID=2")
        self.db.execute("UPDATE Flight SET ExternalRef='ref' WHERE FlightID=2")
        self.reject("UPDATE Flight SET ExternalRef=' REF ' WHERE FlightID=3")

    def test_current_fares_latest_not_historical_minimum(self):
        fares=self.current()
        self.assertEqual(len(fares),8)
        dl=next(r for r in fares if r['FlightID']==4)
        self.assertEqual(dl['PriceUsdCents'],171000)
        ua=next(r for r in fares if r['FlightID']==6)
        self.assertEqual(ua['PriceUsdCents'],134000)
        self.assertIsNone(ua['DestinationID']); self.assertIsNone(ua['HolidayDateID'])
        self.assertNotIn(4,[r['FlightID'] for r in fares if r['PriceUsdCents']<=165000])

    def test_current_fares_ties_cabins_and_price_id(self):
        self.db.execute("INSERT INTO FlightPrice(FlightID,CabinClass,PriceUsdCents,CapturedAt) VALUES (1,'Economy',160000,'2026-10-10 09:00:00')")
        newest=self.db.execute('SELECT last_insert_rowid()').fetchone()[0]
        fare=next(r for r in self.current() if r['FlightID']==1 and r['CabinClass']=='Economy')
        self.assertEqual(fare['PriceID'],newest)
        self.db.execute("INSERT INTO FlightPrice(FlightID,CabinClass,PriceUsdCents,CapturedAt) VALUES (1,'Economy',100,'2026-09-01 00:00:00')")
        self.assertEqual(next(r for r in self.current() if r['FlightID']==1 and r['CabinClass']=='Economy')['PriceID'],newest)
        self.assertEqual(next(r for r in self.current() if r['FlightID']==1 and r['CabinClass']=='Business')['PriceUsdCents'],520000)

    def test_connections_enforce_foreign_keys(self):
        with tempfile.TemporaryDirectory() as folder:
            path=Path(folder)/'test.db'
            c=connect(path); initialize(c); c.close()
            for _ in range(2):
                c=connect(path)
                try:
                    self.assertEqual(c.execute('PRAGMA foreign_keys').fetchone()[0],1)
                    with self.assertRaises(sqlite3.IntegrityError):c.execute('DELETE FROM City WHERE CityID=1')
                finally:c.close()
        self.db.execute('PRAGMA foreign_keys=OFF')
        with self.assertRaises(ValueError):apply_atomic(self.db,['SELECT 1;'])

    def test_initialize_rerun_preserves_all_data(self):
        before='\n'.join(self.db.iterdump())
        with self.assertRaises(ValueError):initialize(self.db)
        self.assertEqual(before,'\n'.join(self.db.iterdump()))

    def test_seed_rerun_rolls_back(self):
        before='\n'.join(self.db.iterdump())
        with self.assertRaises(sqlite3.IntegrityError):apply_atomic(self.db,[(ROOT/'03_seed.sql').read_text()])
        self.assertFalse(self.db.in_transaction)
        self.assertEqual(before,'\n'.join(self.db.iterdump()))

    def test_failed_schema_seed_transaction_leaves_empty_database(self):
        c=connect()
        try:
            with self.assertRaises(sqlite3.IntegrityError):
                apply_atomic(c,[(ROOT/'01_schema.sql').read_text(),(ROOT/'02_indexes.sql').read_text(),(ROOT/'03_seed.sql').read_text(),"INSERT INTO PreferredAirline VALUES (999,999);"])
            self.assertEqual(c.execute("SELECT name FROM sqlite_master WHERE name NOT LIKE 'sqlite_%'").fetchall(),[])
            self.assertEqual(initialize(c),COUNTS)
        finally:c.close()

    def test_partial_mutation_rolls_back(self):
        before='\n'.join(self.db.iterdump())
        with self.assertRaises(sqlite3.IntegrityError):
            apply_atomic(self.db,["UPDATE UserPreference SET MaxStops=4; INSERT INTO PreferredAirline VALUES (999,1);"])
        self.assertEqual(before,'\n'.join(self.db.iterdump()))

    def test_identity_does_not_reuse_deleted_maximum(self):
        self.db.execute("INSERT INTO AppUser(FullName,Email) VALUES ('A','a@example.com')")
        first=self.db.execute('SELECT last_insert_rowid()').fetchone()[0]
        self.db.execute('DELETE FROM AppUser WHERE UserID=?',(first,))
        self.db.execute("INSERT INTO AppUser(FullName,Email) VALUES ('B','b@example.com')")
        self.assertGreater(self.db.execute('SELECT last_insert_rowid()').fetchone()[0],first)

    def test_index_coverage(self):
        checks=[("SELECT PriceUsdCents FROM FlightPrice WHERE FlightID=1 AND CabinClass='Economy' ORDER BY CapturedAt DESC,PriceID DESC LIMIT 1",'IX_FlightPrice_Current'),('SELECT * FROM PreferredAirline WHERE AirlineID=1','IX_PreferredAirline_Airline'),("SELECT * FROM FlightSegment WHERE DepartureAirportID=1 AND DepartureTime>='2026-01-01'",'IX_FlightSegment_Departure')]
        for query,index in checks:
            with self.subTest(index=index):
                plan=' '.join(str(r) for r in self.db.execute('EXPLAIN QUERY PLAN '+query))
                self.assertIn(index,plan)
                if index=='IX_FlightPrice_Current':self.assertNotIn('TEMP B-TREE',plan)


if __name__ == '__main__':
    unittest.main()
