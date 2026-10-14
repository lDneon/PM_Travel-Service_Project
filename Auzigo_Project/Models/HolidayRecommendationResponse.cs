namespace Auzigo.Models;

// Transport models, not SQLite entities or bookable itineraries.
// BaseFareUsd is a fixed one-way base fare, not a party total or surcharge quote.
// Providers must supply USD values; this model does not perform currency conversion.
public sealed record HolidayRecommendation(
    string RecommendationId,
    string DestinationAirport,
    string DestinationName,
    DateTimeOffset DepartureTime,
    decimal BaseFareUsd)
{
    public string Currency => "USD";
}

public sealed record HolidayRecommendationResponse(IReadOnlyList<HolidayRecommendation> Recommendations);
