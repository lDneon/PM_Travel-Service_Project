using Auzigo.Models;

namespace Auzigo.Services;

public interface IFlightService
{
    /// <summary>
    /// Searches using already validated criteria. Future providers must match airports
    /// (case-insensitive) and departure date, apply the optional inclusive USD budget
    /// and maximum stops, and match an optional airline case-insensitively.
    /// Return total prices in USD; never relabel another currency as USD.
    /// Sort by price ascending, then departure time, then ordinal offer ID.
    /// An empty list means no matches for an implemented provider. The Phase 1
    /// placeholder always returns empty and does not establish actual availability.
    /// Honor cancellation with OperationCanceledException. Provider failures must
    /// propagate as failures, never masquerade as empty results; provider-specific
    /// exception mapping and fare/date semantics will be agreed at integration time.
    /// Null criteria throw ArgumentNullException. No booking or persistence side effects.
    /// </summary>
    Task<IReadOnlyList<Flight>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default);
}
