# Source discrepancy and decision ledger

The authoritative inputs are the seven files in source/sqlserver-phase1, frozen by SHA256SUMS.
Their originals have not been repaired or edited. This ledger distinguishes migration decisions
from unresolved product rules. The approved plan is preserved verbatim in APPROVED_PLAN.txt;
subsequent PM approvals explicitly settled PriceID naming, cents names and collation policy.

| Source evidence | Discrepancy / decision | Implementation or deferred outcome |
|---|---|---|
| AuzigoCreate:1; AuzigoCreateTables:1 | `*` instead of opening `/*` | New SQLite schema has valid comments; malformed original files remain byte-for-byte preserved. Database creation wrapper is replaced by explicit file initialization. |
| Documentation/ER; AuzigoCreateTables | 14 tables documented; 13 delivered; PreferredAirline only dropped | Restored documented composite key and two FKs. No invented bridge seed rows. |
| Documentation script list | Constraint-test SQL missing | Authored SQLite-native automated unittest suite, not a fabricated copy of missing DBA tests. |
| CreateIndexes.sql | 14 indexes supplied, 15 claimed | Coverage review retains purposes, translates INCLUDE and adds justified reverse bridge lookup; no arbitrary count target. |
| SampleDataTest.sql | 84 inserts supplied, 90 rows claimed | All 84 loaded and reconciled. Six missing rows are not inferred or fabricated. |
| AuzigoCreateTables:189–194 | MaxStops allowed at most 3 | Explicit PM-approved target allows NULL or 0–4; API unchanged. |
| PriceUsd, MaxBudgetUsd, MaxPriceUsd | SQL Server decimal money types | Exact integer cents, approved *UsdCents names and same positive numeric range/nullability. |
| FlightPrice.PriceID; Q5 in TestQueries.sql | Previously requested FlightPriceID does not exist; timestamp ties nondeterministic | PM explicitly retained PriceID; current ranking uses CapturedAt DESC, PriceID DESC per flight/cabin. |
| No COLLATE clauses or source database metadata | Original SQL Server comparison behavior unknown | Explicit PM-approved SQLite target policy implemented and tested; not asserted as source equivalence. See README for ASCII lowercasing, NOCASE, BINARY and whitespace rules. |
| SQL Server NVARCHAR/CHAR, identity | Engine-specific storage and assignment | STRICT TEXT/INTEGER checks, canonical identifiers, UTC text, AUTOINCREMENT. Text limits count SQLite characters, not SQL Server UTF-16 code units; rolled-back identity gaps need not match SQL Server. Disclosed physical distinctions. |
| SampleDataTest.sql:160–178, 92–96 | DL41 Nov22 tagged Thanksgiving Nov26–29; UA840 Mar24 tagged Easter Mar26–29 | Existing valid relational rows/tags preserved; no calendar eligibility rule invented. |
| UA840 price history | Latest Economy 1340 has NULL tags; older 1325 has tags | Current query returns latest 134000 cents with NULL tags; no tagged-history fallback. |
| HolidayDestination fields | Ratings and review counts absent | No new columns or values added; business clarification pending. |
| Flight/FlightSegment seeds | Six outbound itineraries, eight segments, no returns | Preserved; no reverse flights generated or roundtrip execution implemented. |
| FlightChange seeds | Delay/reschedule log does not update schedule | Logs and underlying flights preserved. No interpretation of authoritative schedule changes. |
| TestQueries.sql C10 | Global/budget-based counts do not prove individual cascades | New tests isolate each of 18 FK edges and assert affected children, plus orphan rejection. |
| Segment constraints | No cross-row continuity/FlightDate agreement enforcement | Existing local constraints preserved; no new itinerary business rules invented. |
| Test setup instructions | Destructive drop/recreate, seed rerun fails | Fresh-database-only initializer, transactional schema/index/seed, rerun rejection and rollback tests; no silent reset. |

No SQL Server service was accessed and no cross-engine execution equivalence is claimed.
The unresolved eligibility/ratings questions do not block this foundation, but do block
corresponding provider/product behavior. No application integration or business-rule
expansion is included. The original files' hashes are validated during seed verification.
