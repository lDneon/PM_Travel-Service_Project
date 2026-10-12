using System.ComponentModel.DataAnnotations;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Auzigo.Tests;

public class SearchContractTests
{
    internal static SearchCriteria Criteria(bool holiday = false)
    {
        SearchCriteria criteria = holiday ? new HolidaySearchCriteria() : new SearchCriteria();
        criteria.DepartureAirport = "SYD";
        criteria.DestinationAirport = "LAX";
        criteria.DepartureDate = new DateOnly(2030, 1, 1);
        return criteria;
    }

    private static List<ValidationResult> Validate(SearchCriteria criteria)
    {
        using var services = new ServiceCollection()
            .AddSingleton<TimeProvider>(new FixedClock())
            .AddScoped<RequestUtcDate>().BuildServiceProvider();
        using var scope = services.CreateScope();
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(criteria, new ValidationContext(criteria, scope.ServiceProvider, null), errors, true);
        return errors;
    }

    [Fact]
    public void OmittedFieldsPreserveDefaults()
    {
        var criteria = Criteria();
        Assert.Equal(TripType.OneWay, criteria.TripType);
        Assert.Equal(1, criteria.AdultCount);
        Assert.Equal(0, criteria.ChildCount);
        Assert.Null(criteria.ReturnDate);
        Assert.Empty(Validate(criteria));
    }

    [Theory]
    [InlineData(false, 0, false)]
    [InlineData(false, 1, true)]
    [InlineData(false, 4, true)]
    [InlineData(false, 5, true)]
    [InlineData(false, 10, true)]
    [InlineData(false, 11, false)]
    [InlineData(true, 0, false)]
    [InlineData(true, 1, true)]
    [InlineData(true, 4, true)]
    [InlineData(true, 5, false)]
    [InlineData(true, 10, false)]
    [InlineData(true, 11, false)]
    public void AdultLimitsAreDistinct(bool holiday, int adults, bool valid)
    {
        var criteria = Criteria(holiday);
        criteria.AdultCount = adults;
        var errors = Validate(criteria);
        Assert.Equal(valid, errors.Count == 0);
        if (!valid) Assert.Contains(errors, e => e.MemberNames.Contains(nameof(SearchCriteria.AdultCount)));
    }

    [Theory]
    [InlineData(false, -1, false)]
    [InlineData(false, 0, true)]
    [InlineData(false, 4, true)]
    [InlineData(false, 5, false)]
    [InlineData(true, -1, false)]
    [InlineData(true, 0, true)]
    [InlineData(true, 4, true)]
    [InlineData(true, 5, false)]
    public void ChildLimitsApplyToBothContracts(bool holiday, int children, bool valid)
    {
        var criteria = Criteria(holiday);
        criteria.ChildCount = children;
        Assert.Equal(valid, Validate(criteria).Count == 0);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(999, false)]
    public void OnlySupportedTripTypesAreValid(int type, bool valid)
    {
        foreach (var holiday in new[] { false, true })
        {
            var criteria = Criteria(holiday);
            criteria.TripType = (TripType)type;
            criteria.ReturnDate = criteria.DepartureDate;
            Assert.Equal(valid, Validate(criteria).Count == 0);
        }
    }

    [Theory]
    [InlineData(TripType.OneWay, null, true)]
    [InlineData(TripType.Roundtrip, null, false)]
    [InlineData(TripType.OneWay, -1, false)]
    [InlineData(TripType.Roundtrip, -1, false)]
    [InlineData(TripType.OneWay, 0, true)]
    [InlineData(TripType.Roundtrip, 0, true)]
    [InlineData(TripType.OneWay, 365, true)]
    [InlineData(TripType.Roundtrip, 365, true)]
    [InlineData(TripType.OneWay, 366, false)]
    [InlineData(TripType.Roundtrip, 366, false)]
    public void ReturnDateIsConditionalAndBoundedForBothContracts(TripType type, int? offset, bool valid)
    {
        foreach (var holiday in new[] { false, true })
        {
            var criteria = Criteria(holiday);
            criteria.TripType = type;
            criteria.ReturnDate = offset is { } days ? criteria.DepartureDate!.Value.AddDays(days) : null;
            Assert.Equal(valid, Validate(criteria).Count == 0);
        }
    }

    [Theory]
    [InlineData(TripType.OneWay)]
    [InlineData(TripType.Roundtrip)]
    public void ReturnBeforeDepartureIsRejectedEvenInsideWindow(TripType type)
    {
        var criteria = Criteria();
        criteria.TripType = type;
        criteria.ReturnDate = criteria.DepartureDate;
        criteria.DepartureDate = criteria.DepartureDate!.Value.AddDays(1);
        Assert.Contains(Validate(criteria), e => e.ErrorMessage == "Return date cannot be earlier than departure date.");
    }

    [Fact]
    public async Task TravelerMetadataAndOptionalReturnDoNotChangeOneWayResultsOrPrices()
    {
        var service = new FlightService(new RequestUtcDate(new FixedClock()));
        var criteria = Criteria();
        var baseline = await service.SearchAsync(criteria);
        criteria.AdultCount = 10;
        criteria.ChildCount = 4;
        criteria.ReturnDate = criteria.DepartureDate!.Value.AddDays(365);
        var result = await service.SearchAsync(criteria);
        Assert.Equal(baseline.Select(f => (f.Id, f.Price, f.Currency, f.DepartureTime)),
            result.Select(f => (f.Id, f.Price, f.Currency, f.DepartureTime)));
    }
}
