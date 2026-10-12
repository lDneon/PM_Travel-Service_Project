using Auzigo.Models;

namespace Auzigo.Services;

// Fictional development fixtures, never actual availability or bookable offers.
// Fixed dates keep searches reproducible; MVC's existing date validation still applies.
// Create fresh objects per request because the public Flight model is mutable.
internal static class SampleFlightData
{
    internal static Flight[] Create() =>
    [
        Create("SAMPLE-04", "Sample Pacific", "SYD", "LAX", 1, 12, 0, 900m, 1),
        Create("SAMPLE-03", "Sample Pacific", "SYD", "LAX", 1, 9, 0, 900m, 1),
        Create("SAMPLE-02", "Sample Pacific", "SYD", "LAX", 1, 9, 0, 900m, 0),
        Create("SAMPLE-01", "Sample Connect", "SYD", "LAX", 1, 15, 0, 700m, 2),
        Create("SAMPLE-05", "Sample Direct", "SYD", "LAX", 1, 8, 0, 1200m, 0),
        Create("SAMPLE-06", "Sample Pacific", "SYD", "LAX", 2, 9, 0, 850m, 1),
        Create("SAMPLE-07", "Sample Pacific", "SYD", "SFO", 1, 9, 0, 800m, 1),
        Create("SAMPLE-08", "Sample Pacific", "MEL", "LAX", 1, 9, 0, 800m, 1),
        Create("SAMPLE-09", "Sample Night", "SYD", "LAX", 1, 0, 0, 1300m, 4),
        Create("SAMPLE-10", "Sample Night", "SYD", "LAX", 1, 23, 59, 1400m, 3)
    ];

    private static Flight Create(string id, string airline, string origin, string destination,
        int day, int hour, int minute, decimal price, int stops)
    {
        // Both sample Australian origins use +11:00 on these dates.
        var departure = new DateTimeOffset(2026, 11, day, hour, minute, 0, TimeSpan.FromHours(11));
        return new Flight
        {
            Id = id, Airline = airline, DepartureAirport = origin,
            DestinationAirport = destination, DepartureTime = departure,
            ArrivalTime = departure.AddHours(14 + stops * 3).ToOffset(TimeSpan.Zero),
            Price = price, Currency = "USD", Stops = stops
        };
    }
}
