using Auzigo.Models;

namespace Auzigo.Services;

// Fictional development fixtures, never actual availability or bookable offers.
// Dates are today and tomorrow relative to the service's single UTC clock snapshot.
// Freezing that clock makes the catalog reproducible without expiring in development.
// Create fresh objects per request because the public Flight model is mutable.
internal static class SampleFlightData
{
    internal static Flight[] Create(DateOnly sampleDate) =>
    [
        Create("SAMPLE-04", "Sample Pacific", "SYD", "LAX", sampleDate, 12, 0, 900m, 1),
        Create("SAMPLE-03", "Sample Pacific", "SYD", "LAX", sampleDate, 9, 0, 900m, 1),
        Create("SAMPLE-02", "Sample Pacific", "SYD", "LAX", sampleDate, 9, 0, 900m, 0),
        Create("SAMPLE-01", "Sample Connect", "SYD", "LAX", sampleDate, 15, 0, 700m, 2),
        Create("SAMPLE-05", "Sample Direct", "SYD", "LAX", sampleDate, 8, 0, 1200m, 0),
        Create("SAMPLE-06", "Sample Pacific", "SYD", "LAX", sampleDate.AddDays(1), 9, 0, 850m, 1),
        Create("SAMPLE-07", "Sample Pacific", "SYD", "SFO", sampleDate, 9, 0, 800m, 1),
        Create("SAMPLE-08", "Sample Pacific", "MEL", "LAX", sampleDate, 9, 0, 800m, 1),
        Create("SAMPLE-09", "Sample Night", "SYD", "LAX", sampleDate, 0, 0, 1300m, 4),
        Create("SAMPLE-10", "Sample Night", "SYD", "LAX", sampleDate, 23, 59, 1400m, 3)
    ];

    private static Flight Create(string id, string airline, string origin, string destination,
        DateOnly date, int hour, int minute, decimal price, int stops)
    {
        // Fixed synthetic offset, not an Australian DST/timezone calculation.
        // Retains the fixture's local-date/UTC-date distinction in every season.
        var departure = new DateTimeOffset(date.ToDateTime(new TimeOnly(hour, minute)), TimeSpan.FromHours(11));
        return new Flight
        {
            Id = id, Airline = airline, DepartureAirport = origin,
            DestinationAirport = destination, DepartureTime = departure,
            ArrivalTime = departure.AddHours(14 + stops * 3).ToOffset(TimeSpan.Zero),
            Price = price, Currency = "USD", Stops = stops
        };
    }
}
