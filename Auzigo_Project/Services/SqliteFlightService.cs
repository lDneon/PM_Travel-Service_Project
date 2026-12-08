using System.Globalization;
using Auzigo.Data.Sqlite;
using Auzigo.Models;
using Microsoft.Data.Sqlite;

namespace Auzigo.Services;

// Explicitly enabled with Flights:Provider=Sqlite; sample search remains the default.
internal sealed class SqliteFlightService(ISqliteConnectionFactory connections) : IFlightService
{
    public Task<IReadOnlyList<Flight>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using var connection = connections.Open(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            using var transaction = connection.BeginTransaction(deferred: true);
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            // Rank before any user filters. LEFT JOINs retain malformed fare-bearing rows.
            // One statement within a read transaction gives fares/segments a consistent snapshot.
            command.CommandText = """
                WITH ranked AS (
                    SELECT *, ROW_NUMBER() OVER (
                        PARTITION BY FlightID, CabinClass ORDER BY CapturedAt DESC, PriceID DESC
                    ) AS rn FROM FlightPrice WHERE CabinClass = $cabin
                )
                SELECT p.FlightID, f.FlightID, f.FlightDate, a.AirlineName,
                       p.PriceUsdCents, p.CapturedAt, s.SegmentOrder,
                       dep.IataCode, arr.IataCode, s.DepartureTime, s.ArrivalTime
                FROM ranked p
                LEFT JOIN Flight f ON f.FlightID = p.FlightID
                LEFT JOIN Airline a ON a.AirlineID = f.AirlineID
                LEFT JOIN FlightSegment s ON s.FlightID = f.FlightID
                LEFT JOIN Airport dep ON dep.AirportID = s.DepartureAirportID
                LEFT JOIN Airport arr ON arr.AirportID = s.ArrivalAirportID
                WHERE p.rn = 1
                ORDER BY p.FlightID, s.SegmentOrder
                """;
            command.Parameters.AddWithValue("$cabin", "Economy");
            var all = new List<Flight>();
            Itinerary? current = null;
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var id = Integer(reader, 0);
                    if (current is null || current.Id != id)
                    {
                        if (current is not null) all.Add(current.Complete());
                        current = new Itinerary(reader, id);
                    }
                    current.AddSegment(reader);
                }
            }
            if (current is not null) all.Add(current.Complete());
            cancellationToken.ThrowIfCancellationRequested();
            transaction.Commit();
            // All current Economy itineraries have been validated, even unrelated ones.
            var matches = new List<Flight>();
            foreach (var flight in all)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (string.Equals(flight.DepartureAirport, criteria.DepartureAirport, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(flight.DestinationAirport, criteria.DestinationAirport, StringComparison.OrdinalIgnoreCase) &&
                    DateOnly.FromDateTime(flight.DepartureTime.DateTime) == criteria.DepartureDate &&
                    (criteria.Budget is null || flight.Price <= criteria.Budget) &&
                    (criteria.MaximumStops is null || flight.Stops <= criteria.MaximumStops) &&
                    (string.IsNullOrWhiteSpace(criteria.PreferredAirline) ||
                     string.Equals(flight.Airline, criteria.PreferredAirline, StringComparison.OrdinalIgnoreCase)))
                    matches.Add(flight);
            }
            IReadOnlyList<Flight> result = matches.OrderBy(f => f.Price).ThenBy(f => f.DepartureTime)
                .ThenBy(f => f.Id, StringComparer.Ordinal).ToArray();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(result);
        }
        catch
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
    }

    private static InvalidDataException Malformed() => new("Malformed SQLite flight itinerary.");
    private static long Integer(SqliteDataReader row, int column) =>
        row.GetValue(column) is long value ? value : throw Malformed();
    private static string Text(SqliteDataReader row, int column) =>
        row.GetValue(column) is string { Length: > 0 } value ? value : throw Malformed();
    private static DateTimeOffset Timestamp(SqliteDataReader row, int column) =>
        DateTimeOffset.TryParseExact(Text(row, column), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var value)
            ? value : throw Malformed();
    private static string Airport(SqliteDataReader row, int column)
    {
        var code = Text(row, column);
        if (code.Length != 3 || code.Any(c => c is < 'A' or > 'Z')) throw Malformed();
        return code;
    }

    private sealed class Itinerary
    {
        internal long Id { get; }
        private readonly DateOnly flightDate;
        private readonly Flight flight;
        private int segments;
        internal Itinerary(SqliteDataReader row, long id)
        {
            Id = id;
            if (id < int.MinValue || id > int.MaxValue || Integer(row, 1) != id) throw Malformed();
            if (!DateOnly.TryParseExact(Text(row, 2), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out flightDate)) throw Malformed();
            var cents = Integer(row, 4);
            if (cents is < 1 or > 9_999_999_999) throw Malformed();
            _ = Timestamp(row, 5); // Validate selected observation without applying freshness rules.
            flight = new Flight
            {
                Id = "auzigo:flight:" + id.ToString(CultureInfo.InvariantCulture) + ":economy",
                Airline = Text(row, 3), Price = cents / 100m, Currency = "USD"
            };
        }
        internal void AddSegment(SqliteDataReader row)
        {
            if (Integer(row, 6) != segments + 1) throw Malformed();
            var departure = Airport(row, 7); var arrival = Airport(row, 8);
            var departureTime = Timestamp(row, 9); var arrivalTime = Timestamp(row, 10);
            if (departure == arrival || arrivalTime <= departureTime) throw Malformed();
            if (segments == 0)
            {
                if (DateOnly.FromDateTime(departureTime.UtcDateTime) != flightDate) throw Malformed();
                flight.DepartureAirport = departure; flight.DepartureTime = departureTime;
            }
            else if (flight.DestinationAirport != departure || departureTime < flight.ArrivalTime)
                throw Malformed();
            flight.DestinationAirport = arrival; flight.ArrivalTime = arrivalTime;
            segments++;
        }
        internal Flight Complete()
        {
            if (segments == 0) throw Malformed();
            flight.Stops = segments - 1;
            return flight;
        }
    }
}
