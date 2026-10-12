using Auzigo.Models;

namespace Auzigo.Services;

// Placeholder only: no external requests, fabricated offers, or database operations.
public class FlightService : IFlightService
{
    /// <inheritdoc />
    public Task<IReadOnlyList<Flight>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<Flight>>(Array.Empty<Flight>());
    }
}
