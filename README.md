# Auzigo

A travel-planning website for Australians exploring flight options to the United States. Built with ASP.NET Core MVC, Razor, vanilla JavaScript and the approved SQLite data layer. This is an academic project, not a booking or payment service.

## Run locally

Requires .NET SDK 10. Node.js runs the JavaScript tests; Python 3.9+ with SQLite 3.37+ runs the database checks. No frontend package installation is needed.

```sh
dotnet restore PM_Travel-Service_Project.sln
dotnet build PM_Travel-Service_Project.sln --configuration Release
ASPNETCORE_ENVIRONMENT=Development dotnet run --project Auzigo_Project --no-launch-profile --urls http://127.0.0.1:5051
```

Open `http://127.0.0.1:5051`. For a dynamically assigned port, use `http://127.0.0.1:0` and read the chosen port from the startup output. Kestrel cannot bind `http://localhost:0`. The existing launch profiles use fixed localhost ports 5001 (HTTP) and 7001 (HTTPS); HTTPS requires a trusted development certificate.

## Run the production package

Publish before running in Production so generated static-asset manifests and compressed assets resolve correctly:

```sh
dotnet publish Auzigo_Project/Auzigo.csproj --configuration Release --output /tmp/auzigo-publish
cd /tmp/auzigo-publish
ASPNETCORE_ENVIRONMENT=Production dotnet Auzigo.dll --urls http://127.0.0.1:5051
```

The local demonstration uses HTTP loopback. A public deployment needs its own HTTPS configuration; no deployment is performed by these commands.

## Five-minute demonstration

1. Open the homepage and use **Demo flights** with **SYD → LAX**, departing **UTC today**. Seven fictional sample options should appear.
2. Expand **Travellers & filters**. A USD budget of 1,000 leaves four matches; choose **Nonstop** as well to leave one.
3. Open a flight’s details to inspect dates, offsets and its reference. Demo fares are fixed base fares, not party totals or bookable offers.
4. Try **SYD → SFO** today, or **SYD → LAX** tomorrow. Other dates/routes may correctly return no matches.
5. Open **Destinations**, leave the recommendation destination empty and submit. An honest unavailable message appears inline; the recommendation provider is not implemented.
6. Check the site at a 390px mobile width, use the menu and keyboard airport suggestions, and visit the supporting pages.
7. Optionally select **Live fares**. With provider credentials configured, this calls the external API. Without credentials, a recoverable message links back to demo search. Live roundtrips require a return date.

## Flight data sources

The `/Flights/Search` route uses the existing `IFlightService` contract. Its default provider is the deterministic fictional sample service; samples roll with the request’s UTC date. The live route `/FlightsApi/Search` uses the separate external API client. The UI identifies each source and renders both kinds of results.

### Optional SQLite activation

The approved SQLite schema, indexes and original seed remain unchanged. Create a **new disposable database** using the existing initializer:

```sh
python3 database/sqlite/foundation.py /tmp/auzigo-demo.sqlite
Flights__Provider=Sqlite Sqlite__DatabasePath=/tmp/auzigo-demo.sqlite \
  ASPNETCORE_ENVIRONMENT=Development dotnet run --project Auzigo_Project --no-launch-profile --urls http://127.0.0.1:5051
```

The initializer refuses nonempty schemas. The application opens the configured file read-only and never creates, migrates or reseeds it. Configuration accepts `Flights:Provider` values `Sample` (default) or `Sqlite`. SQLite requires an absolute `Sqlite:DatabasePath`; `Sqlite:CommandTimeoutSeconds` defaults to 5 and accepts 1–30.

For the supplied fixture, **SYD → LAX on 2026-12-20** displays the current Economy base fare **1385.00 USD**. The application’s existing today-through-365-days validation still applies; this historical fixture will eventually require a different valid demo date supplied through an approved data update. Do not silently move seed dates or substitute older fares.

See [database documentation](database/README.md) for schema, initialization and data limitations. Provider activation does not implement holiday recommendations, accounts, saved searches, ratings or roundtrip stored itineraries.

### Optional live API

Supply `FlightApi:Key` through the environment (`FlightApi__Key`) or a secure local configuration mechanism. Do not put credentials into tracked configuration, screenshots, command history or reports. Development-mode user secrets use the existing project secret identifier.

The client uses a 25-second timeout and caches nonempty offers for 15 minutes. HTTP-client logging is disabled for this client because the provider puts its key in the URL path. The former unprotected `/api/flight-test` endpoint has been removed. Booking links are emitted only for absolute HTTP(S) URLs. Roundtrip searches exclude offers missing a return leg.

Actual live availability, quote semantics, quota and final pricing must be verified with the provider. Automated tests use controlled responses and do not spend API credits.

## Current feature boundaries

- Flight search, filtering, airport/airline lookup and responsive result rendering work.
- Live search depends on provider configuration and availability.
- Holiday discovery accepts an optional destination, but the registered provider returns 503; the browser explains this without inventing recommendations.
- Account, registration and password-recovery routes are informational GET pages. They collect no credentials and reject POST requests. The approved schema has no authentication credential model.
- Contact pages do not claim to send messages. There are no payments, reservations, airline cancellations or refunds.
- Dates retain the approved UTC validation contract. No surcharges, party-price multiplication, ratings, eligibility rules or schema changes were introduced.

## Verification

```sh
dotnet build PM_Travel-Service_Project.sln --configuration Release
dotnet test PM_Travel-Service_Project.sln --configuration Release --no-build
node --test Auzigo.Tests/Browser/*.test.mjs
python3 database/sqlite/foundation.py --check-seed
python3 -m unittest discover -s database/sqlite/tests -v
```

The finalization regression suite adds coverage for account POST rejection, consistent document structure, SQLite activation, optional-destination form routing, malformed API payloads, unsafe booking URLs and incomplete roundtrip offers. Existing business-contract tests remain in place.

## Frontend and photography

`site.css` owns the shared design system; `home.css` contains the landing/destination compositions, and `search.css` contains search forms and result cards. Shared Razor partials prevent duplicated search forms. All site images, scripts and styles are served locally; no Google Fonts, CDN scripts or frontend framework was added.

Photography sources (locally stored, optimized derivatives):

- Coast hero: [Pexels image 10140032](https://www.pexels.com/photo/10140032/), already used in the original project.
- Los Angeles: [Unsplash source photograph](https://images.unsplash.com/photo-1534190760961-74e8c1c5c3da).
- San Francisco: [Unsplash source photograph](https://images.unsplash.com/photo-1501594907352-04cda38ebc29).
- New York: [Unsplash source photograph](https://images.unsplash.com/photo-1485871981521-5b1fd3805eee).

The arrow wordmark and favicon are code-native project artwork. Legacy image files remain available but are no longer loaded by the redesigned pages.
