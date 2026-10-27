# SQLite Provider Increment B — Senior Cheese review candidate

October 27, 2026. Branch codex/sqlite-provider-increment-b.
Baseline a02005ed616a56aa51f7bfce67db3b4f006a5698 (latest fetched upstream at branch creation).
PM authorized B-01 through B-07. No decisions were changed during implementation.
Uncommitted; no push/merge, active provider change, or Increment C activation.

## Implementation

Internal SqliteFlightService implements unchanged IFlightService and uses the Increment A
ISqliteConnectionFactory. Program.cs still registers the existing sample FlightService;
only tests construct/register the SQLite service. Public Flight/SearchCriteria, controllers,
views, approved schema/indexes/seed scripts and dependency versions remain unchanged.

One parameterized query chooses Economy fares only. ROW_NUMBER partitions by FlightID/CabinClass,
ordered CapturedAt DESC, PriceID DESC; rn=1 selects current recorded fare. The cabin constant is
bound as a parameter; user input is never interpolated into SQL. LEFT JOINs preserve missing
flights, airlines, airports and segments so malformed candidates cannot disappear silently.
The query reads every Economy candidate and ordered segments in one deferred read transaction.
Resources are operation-local and disposed on success, failure or cancellation.

Every current-Economy fare-bearing itinerary is validated BEFORE ANY user filter:
- Flight exists; ID fits the schema's signed integer domain; Airline display name exists.
- Selected cents are an integer within 1..9,999,999,999; selected CapturedAt parses exactly.
- FlightDate and segment timestamps use exact invariant formats; timestamps explicitly become UTC.
- Segment order is contiguous from 1; at least one segment and all referenced airports exist.
- Canonical uppercase three-letter airport codes, different endpoints per segment, arrival > departure.
- Adjacent airports connect; next departure >= preceding arrival (zero layover allowed).
- FlightDate equals first departure's UTC date.

Malformed data throws a generic InvalidDataException with no record, SQL or path in its message.
No partial return, skipping, auto-repair or fallback. SQLite/connection failures propagate.
The existing production MVC exception handler retains safe 500 behavior. No Economy fare means
no offer, including premium-only flights; their itineraries are outside this projection validation.
An unrelated malformed Economy itinerary deliberately fails even a search with impossible filters.
Schema checks do not imply whole-database data integrity; deployment checks remain necessary.

Mapping: first departure and final arrival define route/times; Stops=segment count-1.
Stable ID is auzigo:flight:{invariant FlightID}:economy, independent of PriceID/fare changes.
Read Int64 cents and divide by 100m for exact decimal USD. Apply inclusive Budget directly as
 decimal, preserving sub-cent comparisons and decimal.MaxValue without multiplication overflow.
Airport and airline matching retain .NET OrdinalIgnoreCase; blank airline means no filter and
nonblank airline input is not trimmed. No SQL NOCASE substitution for Unicode airline semantics.
Optional stop filter remains inclusive; >4-stop itineraries may appear in unfiltered results.
Order by price, departure instant, then StringComparer.Ordinal ID. Return fresh DTOs per call.
No party-total, surcharge, country-route, holiday-tag, freshness or live-availability rules.

Use latest stored observation even if old/future-dated; do not fall back to older cheap/tagged fares.
Ignore FlightChange for schedule projection; QF11 delay and HA456 reschedule logs do not mutate the
persisted segment schedule. UTC date comes from criteria/segments; service reads no clock, retaining
existing middleware RequestUtcDate validation semantics without moving static seed dates.

Cancellation is checked before connection, after open, between read/mapping/filter stages and before
return. Original request token wins if cancellation coincides with a native failure. Native calls
remain synchronous; there is no per-query Task.Run or unsupported interrupt bridge. Lock timeout
and cancellation limitations from Increment A remain. Read transaction uses no database writes.

## Verification

Final local Release build: 0 warnings, 0 errors.
Complete .NET suite: 308 passed (248 existing + 60 Increment B cases); no failures/skips.
JavaScript: 14 passed. Python SQLite foundation: 29 passed. DBA source/seed checks: passed.
No new hosted CI run is claimed; commit/push are not authorized. Existing CI runs all .NET tests.

Commands:
- dotnet build --configuration Release
- dotnet test --configuration Release --no-build --logger 'console;verbosity=detailed'
- node --test Auzigo.Tests/Browser/*.test.mjs
- python3 -m unittest discover -s database/sqlite/tests -v
- python3 database/sqlite/foundation.py --check-seed

Tests use isolated disposable databases initialized from the unchanged foundation/schema/indexes
and embedded seed fixture. Original seeds are never edited. Negative fixtures deliberately mutate
only disposable databases. Coverage includes:
- Actual Economy seed fares, missing Economy/premium fallback prevention, latest/tied observation,
  budget-after-ranking, future CapturedAt, UA840 latest NULL-tag fare and stable IDs.
- UTC leap/year/day boundaries, segment route/stops, equal layover, >4 stops without filter,
  no FlightChange replay, Unicode/culture matching, inclusive/sub-cent/maximum decimal budgets,
  min/max cents, sorting ties, no party repricing and result object isolation.
- Ten malformed unrelated-candidate cases (no segments, gap, disconnection, overlap, FlightDate,
  missing airline/airport, invalid money/time, orphan fare), with impossible filters to prove
  validation precedes filtering; no-Economy malformed rows excluded.
- Concurrent transactional writer toggling fare/arrival pairs in a test-only WAL database: reads
  never observe mixed versions. This correctness stress test does not establish throughput or
  prove every possible concurrent schedule. Production journal mode is not changed.
- Null/pre-cancelled requests, cancellation after open/disposal, cancellation under an exclusive
  lock followed by retry; existing connection tests retain precise lock-wait evidence.
- MVC test-host-only override: real SQLite results and HTML encoding, 200-empty, 400/501 without
  database access, safe 500 on missing DB/unrelated corruption, unchanged holiday 503, default
  production sample service and unavailable holiday provider registrations.

## Exact change allowlist

1. Auzigo_Project/Services/SqliteFlightService.cs — new internal opt-in service.
2. Auzigo.Tests/Auzigo.Tests.csproj — embed unchanged seed as a test-only resource.
3. Auzigo.Tests/SqliteFlightServiceTests.cs — disposable fixture, service/SQLite tests.
4. Auzigo.Tests/SqliteFlightMvcTests.cs — test-host overrides and MVC regression checks.
5. docs/reviews/SQLITE_INCREMENT_B.md — implementation/review notes.

No changes to Increment A, approved database files, public models, Program.cs, existing services,
controllers, views or CI. Unrelated .DS_Store files and prior planning documents remain untouched.
Review package includes full source, exact patch, hashes, final test logs and approved B decisions
as separate context. Patch reconstruction/ZIP integrity is verified during packaging.

## Outstanding risks and next gate

- Approved global candidate validation/materialization scans the entire current-Economy population.
  No route pushdown, result cap, silent skip or pagination was added. Realistic workload/index
  benchmarking (L-02) is still required before activation; this increment makes no scale claim.
- Native synchronous work can delay cancellation; lock timeout is not a CPU deadline. Full-set
  mapping and sorting may consume memory/time. Different failure scope or interrupt architecture
  requires review, not an unapproved optimization.
- IDs are unique/stable only within a retained database lineage, not across reseeding/reassignment.
- Latest recorded fares may be stale/future-dated. FlightChange is informational. Fixtures remain
  fictional, and view sample-data warnings are unchanged. No booking/availability claims.
- Hosted Linux verification awaits later integration authorization. Deployment filesystem permissions
  remain a deployment check; no production DB configuration or service activation was performed.
- No recommendation eligibility, ratings, roundtrip, surcharge or public cabin-field work.

Senior Cheese and PM review required before commit/push/merge. Production activation remains outside
this change even if source review approves Increment B.
