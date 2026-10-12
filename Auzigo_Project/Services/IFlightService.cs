using Auzigo.Models;

namespace Auzigo.Services;

public interface IFlightService
{
    /// <summary>
    /// Searches using already validated criteria. Implementations match airports
    /// (case-insensitive) and departure calendar date at the timestamp offset,
    /// apply the optional inclusive USD budget
    /// and maximum stops, and match an optional airline exactly, case-insensitively.
    /// Null, empty, or whitespace-only airline preferences mean no airline filter.
    /// Return total prices in USD; never relabel another currency as USD.
    /// Sort by price ascending, then departure time, then ordinal offer ID.
    /// An empty list means no matches. The current implementation searches fictional
    /// clock-relative USD samples for UTC today and tomorrow only; results do not establish actual availability.
    /// Honor cancellation with OperationCanceledException. Provider failures must
    /// propagate as failures, never masquerade as empty results; provider-specific
    /// exception mapping and fare/date semantics will be agreed at integration time.
    /// Null criteria throw ArgumentNullException. No booking or persistence side effects.
    /// </summary>
    Task<IReadOnlyList<Flight>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default);
}
