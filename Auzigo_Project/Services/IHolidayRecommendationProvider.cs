using Auzigo.Models;

namespace Auzigo.Services;

// Schema-independent boundary for the future SQLite adapter owned with the DBA.
// No table names, keys, joins, or database entities are specified here.
public interface IHolidayRecommendationProvider
{
    // Return eligible one-way candidates matching departure airport/date and all
    // supplied destination/airline/budget/stop filters. Omitted destination means
    // discovery. Fares must be fixed USD base fares, with no party multiplication
    // or surcharge. Use requestDate as the authoritative UTC validation date.
    // Preserve cancellation; throw on failure rather than returning an empty list.
    Task<IReadOnlyList<HolidayRecommendation>> FindAsync(
        HolidayRecommendationRequest request, DateOnly requestDate,
        CancellationToken cancellationToken = default);
}
