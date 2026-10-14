# Holiday Recommendations — Increment 2A

## Endpoint and compatibility

GET /api/holiday-recommendations accepts query parameters:

- DepartureAirport and DepartureDate: required.
- DestinationAirport: optional; omit to discover destinations. If supplied, it
  must be three letters and differ from departure (format validation only).
- TripType: OneWay/0 (default) or Roundtrip/1.
- AdultCount: 1–4, default 1. ChildCount: 0–4, default 0.
- ReturnDate: required for Roundtrip; optional for OneWay.
- Budget: optional positive USD base-fare limit, not a party total.
- PreferredAirline and MaximumStops: existing optional filters (0–4 stops).

Both dates use the original request-scoped UTC date, today through day 365
inclusive. Return cannot precede departure. Regular SearchCriteria and the
previous HolidaySearchCriteria remain unchanged and still require a destination.
The new HolidayRecommendationRequest is independent to avoid weakening them.
Equivalent validation rules are intentionally repeated and covered by regressions.

Responses:
- 200: { "recommendations": [] } or an ordered list from a configured provider.
- 400: validation ProblemDetails; no service execution.
- 501: valid roundtrip input; no provider execution.
- 503: data provider unavailable or provider timeout.
- 500: unexpected provider failure, with generic ProblemDetails.
- Client cancellation propagates rather than becoming an empty success response.

The registered provider is deliberately unavailable and returns 503.
This is not a working SQLite recommendation feature yet. No synthetic
recommendations are returned by production registrations.

## Boundaries

Controller -> IHolidayRecommendationService -> IHolidayRecommendationProvider.

The provider receives validated request criteria, the shared UTC snapshot date,
and cancellation token. A future DBA-aligned SQLite adapter must apply all
eligibility/airport/date/airline/budget/stop filters, using actual approved
relationships. No entities, table columns, joins, migrations, connection strings,
or provider packages are introduced here.

Response models are transport contracts, not persistence models. Each recommendation
identifies a destination and fixed one-way BaseFareUsd, not a full itinerary,
party quote, booking, or availability guarantee. Currency is USD by contract;
adapters must supply actual USD fares, never relabel other currencies.
Orchestration sorts by base fare, departure time, ordinal destination airport,
then ordinal recommendation ID. No surcharge, dynamic pricing, or party multiplier.

SQLite table definitions, eligibility rules, query mapping, provider-failure
classification, and authoritative seeded fare data remain DBA/team dependencies.
Roundtrip execution and the $100 surcharge remain deferred.

## Frontend handoff

Import recommendHolidays from the standalone ES module
wwwroot/js/holiday-recommendations.js in the frontend-owned page. It accepts
PascalCase query-field names and returns the JSON response; errors expose
status and errors (field validation messages). Pass an AbortSignal for cancellation.
Render strings with textContent, not innerHTML.

Pass endpoint as a Razor-generated URL when hosting under a path base.
The module defaults to /api/holiday-recommendations, enforces same-origin requests,
and does not attach handlers, change layouts, or render content automatically.

## Verification

Run the solution restore, Release build, and Release tests.
Run browser-helper tests separately with:
node --test Auzigo.Tests/Browser/holiday-recommendations.test.mjs

JavaScript tests use mocked fetch and require no package installation or network.
C# tests use controlled clocks and test-only provider doubles, never live APIs.
