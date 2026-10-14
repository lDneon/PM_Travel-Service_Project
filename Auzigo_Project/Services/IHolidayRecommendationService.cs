using Auzigo.Models;

namespace Auzigo.Services;

public interface IHolidayRecommendationService
{
    // Accepts validated one-way input. Empty results mean a completed search with
    // no matches, not an unavailable provider. Cancellation/errors propagate.
    Task<HolidayRecommendationResponse> RecommendAsync(
        HolidayRecommendationRequest request, CancellationToken cancellationToken = default);
}
