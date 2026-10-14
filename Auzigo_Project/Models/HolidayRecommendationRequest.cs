using System.ComponentModel.DataAnnotations;
using Auzigo.Services;

namespace Auzigo.Models;

// Independent API contract: discovery may omit a destination. The approved
// SearchCriteria/HolidaySearchCriteria contracts remain unchanged.
// Shared business limits are regression-tested against those contracts.
public class HolidayRecommendationRequest : IValidatableObject
{
    // Backward-compatible defaults. Counts are request metadata only:
    // sample prices and availability are not adjusted for the travel party.
    [EnumDataType(typeof(TripType), ErrorMessage = "Trip type must be OneWay or Roundtrip.")]
    public TripType TripType { get; set; } = TripType.OneWay;

    [Range(1, 4, ErrorMessage = "Holiday recommendations require between 1 and 4 adults.")]
    public int AdultCount { get; set; } = 1;

    [Range(0, 4, ErrorMessage = "Child count must be between 0 and 4.")]
    public int ChildCount { get; set; }

    [DataType(DataType.Date)]
    public DateOnly? ReturnDate { get; set; }

    // Format only: airport existence and Australia-to-USA eligibility await a provider.
    [Required, RegularExpression(@"^[A-Za-z]{3}$", ErrorMessage = "Enter a three-letter departure airport code.")]
    public string DepartureAirport { get; set; } = string.Empty;

    [RegularExpression(@"^[A-Za-z]{3}$", ErrorMessage = "Enter a three-letter destination airport code.")]
    public string? DestinationAirport { get; set; }

    [Required, DataType(DataType.Date)]
    public DateOnly? DepartureDate { get; set; }

    [Range(typeof(decimal), "0.01", "79228162514264337593543950335", ErrorMessage = "Budget must be greater than zero.")]
    public decimal? Budget { get; set; }

    [StringLength(100)]
    public string? PreferredAirline { get; set; }

    // Phase 1 guardrails, not airline rules: allow up to four connections and
    // searches up to 365 days ahead. Revisit with the selected provider.
    public const int MaximumAllowedStops = 4;
    public const int MaximumAdvanceDays = 365;

    [Range(0, MaximumAllowedStops, ErrorMessage = "Maximum stops must be between 0 and 4.")]
    public int? MaximumStops { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(DepartureAirport) &&
            string.Equals(DepartureAirport, DestinationAirport, StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult("Departure and destination must differ.", [nameof(DestinationAirport)]);
        }

        // All users use the UTC calendar date, inclusive of today and day 365.
        // This is deliberately not the server timezone or an inferred airport timezone.
        // MVC resolves the authoritative request snapshot from its DI scope.
        // Standalone DataAnnotations callers without a request scope retain clock-based validation.
        var snapshot = validationContext.GetService(typeof(RequestUtcDate)) as RequestUtcDate;
        var today = snapshot?.Today ?? new RequestUtcDate(
            validationContext.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System).Today;
        if (TripType == TripType.Roundtrip && ReturnDate is null)
        {
            yield return new ValidationResult("Return date is required for roundtrip requests.", [nameof(ReturnDate)]);
        }

        if (ReturnDate is { } returnDate)
        {
            if (returnDate < today || returnDate > today.AddDays(MaximumAdvanceDays))
            {
                yield return new ValidationResult("Return date must be between today and 365 days ahead, inclusive (UTC).", [nameof(ReturnDate)]);
            }

            if (DepartureDate is { } departure && returnDate < departure)
            {
                yield return new ValidationResult("Return date cannot be earlier than departure date.", [nameof(ReturnDate)]);
            }
        }

        if (DepartureDate is { } date && (date < today || date > today.AddDays(MaximumAdvanceDays)))
        {
            yield return new ValidationResult("Departure date must be between today and 365 days ahead, inclusive (UTC).", [nameof(DepartureDate)]);
        }
    }
}
