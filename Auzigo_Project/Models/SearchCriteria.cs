using System.ComponentModel.DataAnnotations;

namespace Auzigo.Models;

public class SearchCriteria : IValidatableObject
{
    [Required, RegularExpression(@"^[A-Za-z]{3}$", ErrorMessage = "Enter a three-letter departure airport code.")]
    public string DepartureAirport { get; set; } = string.Empty;

    [Required, RegularExpression(@"^[A-Za-z]{3}$", ErrorMessage = "Enter a three-letter destination airport code.")]
    public string DestinationAirport { get; set; } = string.Empty;

    [Required, DataType(DataType.Date)]
    public DateOnly? DepartureDate { get; set; }

    [Range(typeof(decimal), "0.01", "79228162514264337593543950335", ErrorMessage = "Budget must be greater than zero.")]
    public decimal? Budget { get; set; }

    [StringLength(100)]
    public string? PreferredAirline { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Maximum stops cannot be negative.")]
    public int? MaximumStops { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(DepartureAirport) &&
            string.Equals(DepartureAirport, DestinationAirport, StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult("Departure and destination must differ.", [nameof(DestinationAirport)]);
        }

        // UTC is the initial date boundary until the team agrees on airport-local rules.
        if (DepartureDate is { } date && date < DateOnly.FromDateTime(DateTime.UtcNow))
        {
            yield return new ValidationResult("Departure date cannot be in the past (UTC).", [nameof(DepartureDate)]);
        }
    }
}
