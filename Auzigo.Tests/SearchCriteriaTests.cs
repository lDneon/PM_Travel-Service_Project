using System.ComponentModel.DataAnnotations;
using Auzigo.Models;
using Microsoft.Extensions.DependencyInjection;

namespace Auzigo.Tests;

public sealed class FixedClock : TimeProvider
{
    private readonly DateTimeOffset now;
    public FixedClock() : this(new DateTimeOffset(2030, 1, 1, 0, 30, 0, TimeSpan.Zero)) { }
    public FixedClock(DateTimeOffset now) => this.now = now;
    public override DateTimeOffset GetUtcNow() => now;
}

public class SearchCriteriaTests
{
    internal static SearchCriteria Valid() => new()
    {
        DepartureAirport = "SYD", DestinationAirport = "LAX",
        DepartureDate = new DateOnly(2030, 1, 1)
    };

    private static List<ValidationResult> Validate(SearchCriteria criteria)
    {
        using var services = new ServiceCollection().AddSingleton<TimeProvider>(new FixedClock()).BuildServiceProvider();
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(criteria, new ValidationContext(criteria, services, null), results, true);
        return results;
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(365, true)]
    [InlineData(366, false)]
    public void DateUsesInclusiveUtcWindow(int days, bool valid)
    {
        var criteria = Valid();
        criteria.DepartureDate = criteria.DepartureDate!.Value.AddDays(days);
        Assert.Equal(valid, Validate(criteria).Count == 0);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void StopsAreOptionalAndBounded(int? stops, bool valid)
    {
        var criteria = Valid();
        criteria.MaximumStops = stops;
        Assert.Equal(valid, Validate(criteria).Count == 0);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("AB", false)]
    [InlineData("AB12", false)]
    [InlineData("syd", true)]
    [InlineData("ZZZ", true)]
    public void AirportChecksFormatNotExistence(string code, bool valid)
    {
        var criteria = Valid();
        criteria.DepartureAirport = code;
        Assert.Equal(valid, Validate(criteria).Count == 0);
    }

    [Fact]
    public void SameAirportsAndMissingDateAreRejected()
    {
        var criteria = Valid();
        criteria.DestinationAirport = "syd";
        Assert.Contains(Validate(criteria), x => x.MemberNames.Contains("DestinationAirport"));
        criteria = Valid();
        criteria.DepartureDate = null;
        Assert.Contains(Validate(criteria), x => x.MemberNames.Contains("DepartureDate"));
    }

    [Fact]
    public void OptionalPreferencesAndPositiveBudgetArePreserved()
    {
        var criteria = Valid();
        Assert.Empty(Validate(criteria));
        criteria.Budget = 0;
        Assert.NotEmpty(Validate(criteria));
        criteria.Budget = -1;
        Assert.NotEmpty(Validate(criteria));
        criteria.Budget = 0.01m;
        criteria.PreferredAirline = new string('a', 100);
        Assert.Empty(Validate(criteria));
        criteria.PreferredAirline += "a";
        Assert.NotEmpty(Validate(criteria));
    }
}
