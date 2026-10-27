# Verification results — SQLite foundation

Local validation, 2026-10-26. Baseline 226c4a8a5e6f480b73377218196ccd12eddcdbe2;
branch codex/sqlite-foundation. Uncommitted review candidate.

- SQLite runtime: 3.53.4; required minimum: 3.37.0.
- `python3 -m unittest discover -s database/sqlite/tests -v`: **29 tests passed**,
  including parameterized subcases for constraints, all 18 FK relationships and delete
  actions, source-value reconciliation, identity behavior, current-fare ties, connection
  configuration, exact cents, comparison/canonicalization policy and atomic rollback.
- Source checksums and deterministic converted seed: passed.
- Actual schema: **14 business tables**, **18 foreign keys**, **84 seed rows**,
  **15 explicitly justified indexes** plus automatic key/unique indexes.
- `PRAGMA integrity_check`: ok; `PRAGMA foreign_key_check`: no violations.
- `dotnet build --configuration Release`: passed, **0 warnings, 0 errors**.
- `dotnet test --configuration Release --no-build`: **217 passed**, none failed/skipped.
- `node --test Auzigo.Tests/Browser/*.test.mjs`: **14 passed**.

The original seven DBA files are preserved byte-for-byte. All 84 supplied seed INSERTs
are reconciled field-by-field; defaulted current-UTC columns are intentionally evaluated
at initialization time. The three text comparison groups (ASCII NOCASE, uppercase IATA,
and BINARY descriptive text) are independently tested with case/accent/space differences.

No ASP.NET source, project dependencies or existing workflow were changed. No remote CI
run, SQL Server execution, provider integration or deployment was performed. SQLite
foundation tests are a separate explicit command and are not part of dotnet test.

The review archive contains a full working-tree source snapshot, baseline metadata,
complete diff including additions, inventory, original manifest and archive SHA256SUMS.
Its source bytes, ZIP CRCs, hashes and patch reconstruction are verified during packaging.
