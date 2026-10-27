# Auzigo SQLite foundation — review candidate

Branch: `codex/sqlite-foundation`. Baseline: `226c4a8a5e6f480b73377218196ccd12eddcdbe2`.
No application files, API behavior, existing CI configuration or provider registrations change.
This is a standalone database foundation, not the ASP.NET SQLite provider.

## Files and execution

- `source/sqlserver-phase1/`: seven byte-for-byte original DBA deliverables and SHA256SUMS.
  The Word lock file is intentionally excluded. Never execute the original destructive reset
  against retained data. `APPROVED_PLAN.txt` is the historical approved-plan snapshot;
  subsequent PM approvals retain physical PriceID and specify the collation policy below.
- `sqlite/01_schema.sql`: 14 STRICT tables, restored bridge, constraints/defaults/FKs.
- `sqlite/02_indexes.sql`: coverage-based indexes, including the restored bridge reverse FK.
- `sqlite/03_seed.sql`: the original fixture converted to integer cents, without invented rows.
- `sqlite/04_current_fares.sql`: one current observation per FlightID/CabinClass,
  ordered by CapturedAt DESC, PriceID DESC. This does not implement holiday eligibility.
- `sqlite/foundation.py`: standard-library connection, conversion and atomic initialization tooling.
- `sqlite/tests/test_foundation.py`: automated positive/negative tests and source reconciliation.

Requirements: Python 3.9+ linked to SQLite 3.37.0+; no pip/npm/NuGet dependencies added.
From repository root:

```sh
python3 database/sqlite/foundation.py --check-seed
python3 -m unittest discover -s database/sqlite/tests -v
python3 database/sqlite/foundation.py /absolute/path/to/new-disposable-auzigo.sqlite
```

Initialization refuses any nonempty schema. It does not drop tables or reset data. Schema,
indexes and seeds run in one explicit transaction; errors roll back the entire operation.
A failed new-file initialization may leave an empty file, never a partially populated schema.
A seed rerun fails atomically on uniqueness instead of duplicating rows. Start a separate new
file for a clean fixture. `apply_atomic` refuses existing caller transactions and FK-disabled
connections. Never replace it with Python executescript, which can implicitly commit.

Every connection opened by this tooling enables and verifies `PRAGMA foreign_keys=ON`
before a transaction, including reopened file databases. SQLite cannot persist that setting
for arbitrary external clients: consumers must use the connection factory or explicitly enable
and verify foreign keys on every connection. Future .NET provider wiring must do the same.
Direct SQL users must manage atomic transactions and connection configuration themselves.

## Approved target comparison policy

This is an explicit SQLite target policy, **not verified SQL Server collation equivalence**.

- Email: TEXT COLLATE NOCASE for ASCII case-insensitive uniqueness/comparison; CHECK requires
  ASCII-lowercase canonical storage and no surrounding whitespace. Uppercase ASCII input is
  rejected, not silently rewritten. A caller can trim and ASCII-lowercase before insertion.
  No separate comparison key or Unicode case-folding function is needed: SQLite lower/NOCASE
  match the approved ASCII-only behavior. Non-ASCII accents and accented case remain distinct.
  This does not validate full email syntax or change internal whitespace.
- AirlineName: TEXT COLLATE NOCASE, trimmed nonempty values, display capitalization preserved.
- IATA: uppercase canonical storage; exact length 2 for airlines (ASCII A–Z/0–9), 3 for airports
  (ASCII A–Z). Lowercase, accents, wrong lengths and whitespace are rejected. NOCASE supports
  lowercase lookup input but never stores duplicate differently cased identifiers.
- Other descriptive text uses BINARY; case, accents and surrounding spaces remain unchanged.
  FlightNumber and ExternalRef are identifiers and reject surrounding whitespace; ExternalRef
  uniqueness remains BINARY, not case-insensitive. Nullable ExternalRef permits multiple NULLs.
- Canonical whitespace rejection covers U+0009–000D, U+0020, U+0085, U+00A0, U+1680,
  U+2000–200A, U+2028–2029, U+202F, U+205F, U+3000. No descriptive text is trimmed.
  Embedded NUL is rejected so SQLite string-length and comparison operations cannot hide suffixes.
- Declared text limits are enforced in SQLite characters. Exact SQL Server UTF-16 code-unit
  boundary behavior is not reproduced for supplementary characters; no supplied seeds contain
  such boundary cases. This physical text-limit distinction is disclosed for DBA review.

## Physical mapping

| SQL Server | SQLite target |
|---|---|
| INT IDENTITY | INTEGER PRIMARY KEY AUTOINCREMENT; INT range check |
| INT | INTEGER with signed 32-bit bounds |
| TINYINT | INTEGER 0–255; SegmentOrder >=1; nullable MaxStops 0–4 |
| BIT | INTEGER constrained to 0/1 |
| PriceUsd DECIMAL(10,2) | PriceUsdCents INTEGER, 1–9,999,999,999 |
| MaxBudgetUsd / MaxPriceUsd | MaxBudgetUsdCents / MaxPriceUsdCents, same range or NULL |
| DATE | validated YYYY-MM-DD, years 0001–9999 |
| DATETIME2(0) | validated YYYY-MM-DD HH:MM:SS, UTC seconds; UTC defaults |
| NVARCHAR/CHAR | TEXT with explicit limits and identifier policy above |

Money conversion uses Decimal with sufficient local precision; floats, nonfinite amounts,
overflow and fractional cents fail. Direct SQL cents inputs must already be in cents.
STRICT tables may losslessly coerce numeric text/integral real input; stored monetary types
are INTEGER. No binary floating-point fare calculations occur. API contracts remain USD.
AUTOINCREMENT prevents reuse of committed deleted IDs; rolled-back IDs may be reused,
which is SQLite behavior rather than a claim of exact SQL Server identity-gap equivalence.
The source's 13 identity sequences and original constraint names/defaults are otherwise
retained where representable; SQLite rowid primary keys are inline rather than named PKs.

PreferredAirline has exactly the two documented non-null integer columns, their composite PK,
UserPreference CASCADE and Airline NO ACTION. All 18 logical foreign-key relationships retain
NO ACTION/CASCADE/SET NULL behavior. No additional tables or metadata entities are introduced;
SQLite's internal sqlite_sequence is not a business table.

## Index coverage

Retain the source's 14 explicit index purposes; translate rather than retain INCLUDE syntax:
- Replace IX_FlightPrice_Flight_Captured with IX_FlightPrice_Current on
  (FlightID, CabinClass, CapturedAt DESC, PriceID DESC, PriceUsdCents), supporting current-fare
  ranking and indexed per-flight/per-cabin lookup. Historical cross-cabin timestamp sorting
  can require an additional sort; no speculative duplicate index is added for that report.
- Destination fare index becomes (DestinationID, PriceUsdCents).
- Retain partial unique ExternalRef WHERE ExternalRef IS NOT NULL.
- Add IX_PreferredAirline_Airline because its composite PK only covers PreferenceID as a
  leading column. This supports Airline deletion checks. The resulting 15 explicit indexes
  are justified by coverage, not an attempt to match the documentation's stated count.
- Existing unique keys cover City-to-destination, User-to-preference, flight segment order
  and origin-first airport connections. Existing explicit indexes cover the other FK/search
  prefixes and holiday dates. No unapproved holiday-selection policy is embedded in indexes.

EXPLAIN QUERY PLAN tests verify current-fare lookup (without a temporary sort), departure
search and the restored bridge's reverse lookup. The 84-row fixture cannot establish production
performance; reassess selectivity and query plans with actual workload during provider work.

## Migrated seed counts

| Table | Rows |
|---|---:|
| City | 10 |
| Airline | 5 |
| Airport | 10 |
| AirportConnection | 9 |
| HolidayDestination | 6 |
| HolidayDate | 5 |
| Flight | 6 |
| FlightSegment | 8 |
| FlightPrice | 11 |
| FlightChange | 3 |
| AppUser | 4 |
| UserPreference | 3 |
| SavedSearch | 4 |
| PreferredAirline | 0 |
| **Total** | **84** |

The fixture is DBA-supplied fictional data, not live availability. The converter preserves
all literal values except approved money units and field names. Insertion order produces
stable IDs in a fresh database. UTC defaults omitted by the source are evaluated at load time;
explicit source timestamps remain exact. Independent reconciliation evaluates each original
INSERT's supplied expressions read-only, verifies exactly one lookup result, and compares all
explicitly supplied fields against the migrated row, with Decimal money conversion.
No missing memberships or reverse flights have been added.

## Review and limits

See DISCREPANCIES.md and VERIFICATION.md. Holiday eligibility, destination ratings, cabin
selection for recommendations and application of flight-change logs remain business questions.
The standalone current-fare query returns every cabin separately and preserves NULL tags.
It does not resurrect old affordable/tagged rows; future budget filtering must happen after
ranking. Existing application search, pricing, validation and unavailable-provider behavior
remain untouched. Tests are local; no GitHub Actions run or SQL Server execution is claimed.
The existing workflow does not yet invoke this standalone Python suite; CI wiring requires
follow-up review/authorization. No database file or bytecode is part of the review deliverables.

Technical references:
- https://www.sqlite.org/datatype3.html
- https://www.sqlite.org/stricttables.html
- https://www.sqlite.org/foreignkeys.html
- https://www.sqlite.org/autoinc.html
