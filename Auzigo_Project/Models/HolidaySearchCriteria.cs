using System.ComponentModel.DataAnnotations;

namespace Auzigo.Models;

// Separate contract for a future Holiday Destinations endpoint.
// Never bind holiday input as plain SearchCriteria: that uses the home adult limit.
// Shares date/trip rules and the child range, but tightens adults to 1–4.
public class HolidaySearchCriteria : SearchCriteria
{
    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var result in base.Validate(validationContext))
        {
            yield return result;
        }

        if (AdultCount > 4)
        {
            yield return new ValidationResult("Holiday Destinations allows between 1 and 4 adults.", [nameof(AdultCount)]);
        }
    }
}
