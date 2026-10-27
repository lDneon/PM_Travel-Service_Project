"""Standalone SQLite foundation tooling; not an ASP.NET database provider."""
import argparse
from decimal import Decimal, InvalidOperation, localcontext
import hashlib
import json
from pathlib import Path
import re
import sqlite3

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT.parent / 'source' / 'sqlserver-phase1'
COUNTS = {'City': 10, 'Airline': 5, 'Airport': 10, 'AirportConnection': 9,
          'HolidayDestination': 6, 'HolidayDate': 5, 'Flight': 6,
          'FlightSegment': 8, 'FlightPrice': 11, 'FlightChange': 3,
          'AppUser': 4, 'UserPreference': 3, 'SavedSearch': 4,
          'PreferredAirline': 0}


def usd_to_cents(value):
    """Exact conversion; floats, fractional cents and values outside DECIMAL(10,2) fail."""
    if value is None:
        return None
    if not isinstance(value, (str, Decimal, int)) or isinstance(value, bool):
        raise ValueError('Use a decimal string, Decimal or integer USD amount, not float')
    try:
        amount = Decimal(value)
        if not amount.is_finite() or not Decimal('0.01') <= amount <= Decimal('99999999.99'):
            raise ValueError('USD amount outside supported range')
        # Do not let the caller's Decimal precision round away fractional cents.
        with localcontext() as context:
            context.prec = max(28, len(amount.as_tuple().digits) + 2)
            cents = amount * 100
            if cents != cents.to_integral_value():
                raise ValueError('Fractional cents are not supported')
            return int(cents)
    except InvalidOperation as exc:
        raise ValueError('Invalid decimal amount') from exc


def verify_sources():
    for line in (SOURCE / 'SHA256SUMS').read_text().splitlines():
        expected, name = line.split('  ', 1)
        if hashlib.sha256((SOURCE / name).read_bytes()).hexdigest() != expected:
            raise ValueError('Original source checksum mismatch: ' + name)


def converted_seed():
    """Translate this reviewed fixture only, not arbitrary SQL Server SQL."""
    verify_sources()
    source = (SOURCE / 'SampleDataTest.sql').read_text()
    source = re.sub(r'^USE Auzigo;|^GO\s*$', '', source, flags=re.M)
    for name in ('PriceUsd', 'MaxBudgetUsd', 'MaxPriceUsd'):
        source = re.sub(r'\b' + name + r'\b', name + 'Cents', source)
    # Quoted strings/comments are kept intact; only unquoted monetary literals change.
    token = r"'(?:''|[^'])*'|/\*[\s\S]*?\*/|--[^\n]*|(?<![\w.])\d+\.\d+(?![\w.])"
    converted = re.sub(token, lambda m: str(usd_to_cents(m[0]))
                       if re.fullmatch(r'\d+\.\d+', m[0]) else m[0], source)
    return '-- Converted fixture: exact integer USD cents; original values otherwise retained.\n' + converted


def connect(path=':memory:'):
    if sqlite3.sqlite_version_info < (3, 37, 0):
        raise RuntimeError('SQLite 3.37.0 or newer is required for STRICT tables')
    connection = sqlite3.connect(str(path), isolation_level=None)
    connection.execute('PRAGMA foreign_keys = ON')
    if connection.execute('PRAGMA foreign_keys').fetchone()[0] != 1:
        connection.close()
        raise RuntimeError('Foreign-key enforcement could not be enabled')
    return connection


def statements(script):
    # complete_statement respects semicolons inside quoted strings and comments.
    pending = ''
    for char in script:
        pending += char
        if char == ';' and sqlite3.complete_statement(pending):
            yield pending
            pending = ''
    if pending.strip() and re.sub(r'--[^\n]*|/\*[\s\S]*?\*/', '', pending).strip():
        raise ValueError('Incomplete SQL statement')


def apply_atomic(connection, scripts):
    if connection.in_transaction:
        raise ValueError('Caller must finish its transaction first')
    if connection.execute('PRAGMA foreign_keys').fetchone()[0] != 1:
        raise ValueError('Foreign keys must be enabled before starting a transaction')
    connection.execute('BEGIN IMMEDIATE')
    try:
        for script in scripts:
            for statement in statements(script):
                connection.execute(statement)
        if connection.execute('PRAGMA foreign_key_check').fetchall():
            raise ValueError('Foreign-key reconciliation failed')
        connection.execute('COMMIT')
    except BaseException:
        connection.execute('ROLLBACK')
        raise


def initialize(connection):
    """Fresh database only. A rerun is rejected without dropping or altering data."""
    if connection.execute("SELECT 1 FROM sqlite_master WHERE name NOT LIKE 'sqlite_%'").fetchone():
        raise ValueError('Database is not empty; initialization is not a destructive reset')
    verify_sources()
    if (ROOT / '03_seed.sql').read_text() != converted_seed():
        raise ValueError('Seed SQL differs from the exact source conversion')
    apply_atomic(connection, [(ROOT / name).read_text()
                             for name in ('01_schema.sql', '02_indexes.sql', '03_seed.sql')])
    return row_counts(connection)


def row_counts(connection):
    return {name: connection.execute('SELECT count(*) FROM "' + name + '"').fetchone()[0]
            for name in COUNTS}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('database', nargs='?', help='New/disposable SQLite file to initialize')
    parser.add_argument('--check-seed', action='store_true')
    args = parser.parse_args()
    if args.check_seed:
        if (ROOT / '03_seed.sql').read_text() != converted_seed():
            raise SystemExit('Seed conversion mismatch')
        print('Source hashes and deterministic seed conversion: PASS')
    elif args.database:
        connection = connect(args.database)
        try:
            print(json.dumps(initialize(connection), indent=2))
        finally:
            connection.close()
    else:
        parser.error('Supply a new database path or --check-seed')


if __name__ == '__main__':
    main()
