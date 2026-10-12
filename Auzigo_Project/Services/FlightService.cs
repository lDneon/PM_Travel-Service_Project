using Auzigo.Models;

namespace Auzigo.Services;

// Development sample search only. No live API, exchange rates, booking, or persistence.
public class FlightService(RequestUtcDate requestDate) : IFlightService
{
    /// <inheritdoc />
    public Task<IReadOnlyList<Flight>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        cancellationToken.ThrowIfCancellationRequested();

        // Use the same request snapshot as MVC validation, even across midnight.
        var sampleDate = requestDate.Today;
        var matches = new List<Flight>();
        foreach (var flight in SampleFlightData.Create(sampleDate))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.Equals(flight.DepartureAirport, criteria.DepartureAirport, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(flight.DestinationAirport, criteria.DestinationAirport, StringComparison.OrdinalIgnoreCase) ||
                DateOnly.FromDateTime(flight.DepartureTime.DateTime) != criteria.DepartureDate ||
                (criteria.Budget is { } budget && flight.Price > budget) ||
                (criteria.MaximumStops is { } stops && flight.Stops > stops) ||
                (!string.IsNullOrWhiteSpace(criteria.PreferredAirline) &&
                 !string.Equals(flight.Airline, criteria.PreferredAirline, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            matches.Add(flight);
        }

        IReadOnlyList<Flight> results = matches.OrderBy(f => f.Price)
            .ThenBy(f => f.DepartureTime)
            .ThenBy(f => f.Id, StringComparer.Ordinal)
            .ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(results);
    }
}
