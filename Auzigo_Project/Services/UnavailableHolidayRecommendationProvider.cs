using Auzigo.Models;

namespace Auzigo.Services;

public sealed class HolidayRecommendationsUnavailableException : Exception
{
    public HolidayRecommendationsUnavailableException()
        : base("Holiday recommendation data is not configured.") { }
}

// Explicitly unavailable until the DBA's authoritative schema and adapter exist.
// Do not substitute sample flight data or fabricated production recommendations.
public sealed class UnavailableHolidayRecommendationProvider : IHolidayRecommendationProvider
{
    public Task<IReadOnlyList<HolidayRecommendation>> FindAsync(
        HolidayRecommendationRequest request, DateOnly requestDate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        throw new HolidayRecommendationsUnavailableException();
    }
}
