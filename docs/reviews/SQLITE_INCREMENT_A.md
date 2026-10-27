# SQLite provider Increment A — review candidate

October 27, 2026. Branch codex/sqlite-provider-increment-a.
Baseline f8a88db84e0a7174a33e468997c1d6bcc26eb219, fetched from upstream before work.
Uncommitted; no push, merge, provider activation or public contract changes.

## Delivered scope

- Internal ISqliteConnectionFactory and SqliteConnectionFactory. Every call creates a new
  operation-local connection. Caller owns/disposes successful returns; failed/cancelled opens
  dispose internally. No shared connection, pool, worker thread, search query or active DI wiring.
- SqliteDatabaseOptions snapshots a validated fully qualified filesystem path and timeout at
  factory construction. Blank/relative/URI/memory/NUL paths rejected. SqliteConnectionStringBuilder
  safely handles semicolons in file paths. Path.GetFullPath canonicalizes dot segments; it does
  not resolve symlinks or enforce an allowed directory. Configuration must be operator-controlled.
- Mode=ReadOnly, Foreign Keys=True, Pooling=False, Cache=Private. Every successful open verifies
  PRAGMA foreign_keys=1. Read-only mode fails missing files without creating them. Connections
  permit reads only against the main DB; callers must not toggle settings or attach other DBs.
- Version check requires SQLite >=3.37.0. A once-per-process disposable in-memory reference DB
  proves STRICT creation and datatype rejection. Original schema/index SQL are embedded directly
  from the approved foundation; no copies, edits or target initialization are performed.
- Each target open reads sqlite_schema and compares all non-internal table/index/view/trigger
  definitions against the canonical reference. Includes exact table DDL (constraints, defaults,
  nullability, FKs, STRICT) and explicit indexes. Implicit indexes derive from checked table DDL.
  Unknown user objects, missing indexes and changed constraints are rejected. Internal sqlite_*
  objects are excluded. This conservative exact-DDL gate can reject semantically equivalent
  independently rewritten SQL. It does not claim a general semantic schema equivalence algorithm.
- Schema checks do not scan data or repair orphan rows. Deployment integrity_check and
  foreign_key_check are still required; tests explicitly demonstrate this distinction.

## Dependency selection

Exact PackageReference ranges pin Microsoft.Data.Sqlite [10.0.10],
SQLitePCLRaw.bundle_e_sqlite3 [3.0.5], and native SQLite [3.53.4].
Resolved graph: Microsoft.Data.Sqlite.Core 10.0.10; SQLitePCLRaw.config.e_sqlite3,
SQLitePCLRaw.core and SQLitePCLRaw.provider.e_sqlite3 3.0.5. Native runtime observed: 3.53.4
on local macOS arm64. Native package pin prevents that component floating independently.
No EF dependency or migration added. Standard NuGet restore resolves supporting dependencies;
there is no repository lock-file policy introduced in this increment.

The default bundle 2.1.11 initially produced NU1903 (GHSA-2m69-gcr7-jv3q). It is not in the
final resolved graph. Explicit updated bundle and native package remove that advisory.
Final dotnet list package --vulnerable --include-transitive reports no vulnerable packages
from the configured NuGet source. This is a current advisory check, not a security guarantee.
References: https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.10
https://www.nuget.org/packages/SQLitePCLRaw.bundle_e_sqlite3/3.0.5
https://github.com/advisories/GHSA-2m69-gcr7-jv3q

## Configuration and deployment contract

Future binding section: Sqlite:DatabasePath and Sqlite:CommandTimeoutSeconds.
Options are not read by Program.cs and factory is not registered: existing startup needs no
new settings and IFlightService remains FlightService. Approved infrastructure is constructible
and tested independently; activation/binding/readiness wiring belongs to a later authorization.
Example operator configuration for that future wiring:

    Sqlite:DatabasePath = /srv/auzigo/data/approved.sqlite
    Sqlite:CommandTimeoutSeconds = 5

Timeout range is 1..30 seconds, default 5; zero/infinite and excessive values fail configuration.
The provider DefaultTimeout applies to commands created on returned connections unless a caller
overrides it. It bounds busy/locked retry, not all filesystem I/O, schema work or CPU query time;
multiple commands may each consume their timeout. Future consumers must not override with zero.
No hard wall-clock deadline or immediate native interruption is claimed.

Provision an approved immutable database artifact outside the web process using the foundation
initializer. Verify DBA checksums, integrity and foreign keys; record file hash and use a trusted
absolute local path outside wwwroot. Grant service-account read access only. Drain/restart before
replacing a deployed file. Do not use live network files, arbitrary uploaded DBs, migrations or
request-time repair. Target Linux/native artifact validation must run in hosted CI before merge;
only local macOS execution is reported here. Failures propagate internally (safe existing
production exception handling remains unchanged); no fallback data or new error endpoint.

## Cancellation investigation

The interface deliberately uses synchronous Open(CancellationToken), reflecting the actual
provider. Token checked before allocation, after Open, between metadata stages/rows and before
return. If cancellation arrives during a native call that later fails, cleanup occurs and the
request token's OperationCanceledException takes precedence. Cancelled requests return no connection.

Actual pinned provider experiment: ExecuteScalarAsync completed synchronously; calling Cancel
before execution did not cancel. Provider XML documentation explicitly describes Cancel as doing
nothing. No concurrent cross-thread access to SQLite objects or unsafe native interrupt bridge
was introduced. Test timers cancel only the managed token.

With an exclusive writer lock and a 1-second configured timeout:
- Without cancellation: SQLITE_BUSY after 1082 ms; subsequent open succeeds after rollback.
- Cancellation after 100 ms: OperationCanceledException after 1132 ms, after native lock wait;
  retry without that token succeeds. Cancellation is not immediate lock interruption.
- Pre-cancellation: no database file touched/created; original token preserved.

Timings are observations, not guaranteed latency. Automated tests allow scheduler tolerance
(0.8..10 seconds). Long CPU queries remain outside this connection-only increment; future search
must assess work bounds and cancellation needs before activation. Achieving immediate interruption
would require another reviewed design. Reference:
https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/async

## Verification

Final local Release build: PASS, 0 warnings, 0 errors.
Complete .NET suite: 248 passed (217 existing + 31 new cases), no failures/skips.
JavaScript: 14 passed. Python SQLite foundation: 29 passed.
Original DBA checksums and reproducible seed conversion: PASS.
Approved schema/index/seed files, existing CI, Program.cs, controllers/services/models: unchanged.

Commands:
- dotnet build --configuration Release
- dotnet test --configuration Release --no-build --logger 'console;verbosity=detailed'
- node --test Auzigo.Tests/Browser/*.test.mjs
- python3 -m unittest discover -s database/sqlite/tests -v
- python3 database/sqlite/foundation.py --check-seed
- dotnet list Auzigo_Project/Auzigo.csproj package --vulnerable --include-transitive

Tests cover exact approved schema, actual runtime/STRICT support, read-only write rejection and
unchanged DB bytes, independent connections, every-open FK reset, disposal, missing-file retry,
path/timeout options, snapshot options, corrupt/empty DB, incompatible tables/indexes/checks/FKs/
STRICTness, extra objects, failure cleanup, cancellation/locks and metadata-versus-data integrity.
Old-runtime rejection tests exercise the version gate; an old native engine was not installed.
Normal application regression tests continue to prove existing sample behavior and error handling.

## Changed-file allowlist

1. Auzigo_Project/Auzigo.csproj (pins, test internal visibility, embedded unchanged schema resources)
2. Auzigo_Project/Data/Sqlite/SqliteDatabaseOptions.cs
3. Auzigo_Project/Data/Sqlite/SqliteConnectionFactory.cs
4. Auzigo_Project/Data/Sqlite/SqliteSchemaCompatibility.cs
5. Auzigo.Tests/SqliteInfrastructureTests.cs
6. docs/reviews/SQLITE_INCREMENT_A.md

Existing untracked .DS_Store and planning/ are unrelated and untouched. The prior planning document
may be included separately as review context, not as an implementation diff file.

## Remaining gates

Senior Cheese review and PM authorization before commit/push/merge. Hosted CI native/Linux checks
remain pending. No cabin/date/mapping rules, SQLite search, holiday eligibility, ratings, roundtrip
or surcharge work. L-02 realistic workload/index benchmarking belongs to later provider search.
Exact schema gate and cancellation latency are explicit review considerations, not hidden promises.
