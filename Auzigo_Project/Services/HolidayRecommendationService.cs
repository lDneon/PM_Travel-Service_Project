using Auzigo.Models;

namespace Auzigo.Services;

public sealed class HolidayRecommendationService(
    IHolidayRecommendationProvider provider, RequestUtcDate requestDate) : IHolidayRecommendationService
{
    public async Task<HolidayRecommendationResponse> RecommendAsync(
        HolidayRecommendationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (request.TripType != TripType.OneWay)
            throw new NotSupportedException("Only one-way holiday recommendation execution is supported.");

        var candidates = await provider.FindAsync(request, requestDate.Today, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var ordered = candidates.OrderBy(r => r.BaseFareUsd)
            .ThenBy(r => r.DepartureTime)
            .ThenBy(r => r.DestinationAirport, StringComparer.Ordinal)
            .ThenBy(r => r.RecommendationId, StringComparer.Ordinal)
            .ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        return new HolidayRecommendationResponse(ordered);
    }
}
