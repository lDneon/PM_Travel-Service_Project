using Auzigo.Controllers;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Tests;

public class FlightSearchTests
{
    private static SearchCriteria Criteria() => new()
    {
        DepartureAirport = "SYD", DestinationAirport = "LAX",
        DepartureDate = new DateOnly(2030, 1, 1)
    };

    private static async Task<string[]> Ids(SearchCriteria criteria) =>
        (await new FlightService(new RequestUtcDate(new FixedClock())).SearchAsync(criteria)).Select(f => f.Id).ToArray();

    [Fact]
    public async Task SortsByPriceThenDepartureThenOrdinalId()
    {
        Assert.Equal(new[] { "SAMPLE-01", "SAMPLE-02", "SAMPLE-03", "SAMPLE-04",
            "SAMPLE-05", "SAMPLE-09", "SAMPLE-10" }, await Ids(Criteria()));
    }

    [Theory]
    [InlineData("syd", "lax", 1, 7)]
    [InlineData("SYD", "LAX", 2, 1)]
    [InlineData("SYD", "LAX", 3, 0)]
    [InlineData("MEL", "LAX", 1, 1)]
    [InlineData("SYD", "SFO", 1, 1)]
    [InlineData("ZZZ", "LAX", 1, 0)]
    [InlineData("SYD", "ZZZ", 1, 0)]
    public async Task FiltersBothAirportsAndExactDepartureDate(string origin, string destination, int day, int count)
    {
        var criteria = Criteria();
        criteria.DepartureAirport = origin;
        criteria.DestinationAirport = destination;
        criteria.DepartureDate = new DateOnly(2030, 1, day);
        Assert.Equal(count, (await Ids(criteria)).Length);
    }

    [Theory]
    [InlineData("699.99", 0)]
    [InlineData("700", 1)]
    [InlineData("899.99", 1)]
    [InlineData("900", 4)]
    [InlineData("1400", 7)]
    public async Task BudgetIsAnInclusiveDecimalUsdLimit(string budget, int count)
    {
        var criteria = Criteria();
        criteria.Budget = decimal.Parse(budget, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(count, (await Ids(criteria)).Length);
    }

    [Theory]
    [InlineData(null, 7)]
    [InlineData(0, 2)]
    [InlineData(1, 4)]
    [InlineData(2, 5)]
    [InlineData(3, 6)]
    [InlineData(4, 7)]
    public async Task StopLimitIsOptionalAndInclusive(int? stops, int count)
    {
        var criteria = Criteria();
        criteria.MaximumStops = stops;
        Assert.Equal(count, (await Ids(criteria)).Length);
    }

    [Theory]
    [InlineData(null, 7)]
    [InlineData("", 7)]
    [InlineData("   ", 7)]
    [InlineData("sample pacific", 3)]
    [InlineData("Sample", 0)]
    [InlineData("Unknown", 0)]
    public async Task AirlineIsOptionalExactAndCaseInsensitive(string? airline, int count)
    {
        var criteria = Criteria();
        criteria.PreferredAirline = airline;
        Assert.Equal(count, (await Ids(criteria)).Length);
    }

    [Fact]
    public async Task CombinesAllFilters()
    {
        var criteria = Criteria();
        criteria.Budget = 900m;
        criteria.MaximumStops = 0;
        criteria.PreferredAirline = "SAMPLE PACIFIC";
        Assert.Equal(new[] { "SAMPLE-02" }, await Ids(criteria));
    }

    [Fact]
    public async Task LocalMidnightAndEndOfDayAreIncludedEvenWhenUtcDateDiffers()
    {
        var results = await new FlightService(new RequestUtcDate(new FixedClock())).SearchAsync(Criteria());
        var midnight = Assert.Single(results, f => f.Id == "SAMPLE-09");
        Assert.Equal(new DateOnly(2029, 12, 31), DateOnly.FromDateTime(midnight.DepartureTime.UtcDateTime));
        Assert.Contains(results, f => f.Id == "SAMPLE-10" && f.DepartureTime.Hour == 23 && f.DepartureTime.Minute == 59);
    }

    [Fact]
    public async Task ReturnedDataIsUsdDeterministicAndIsolatedBetweenRequests()
    {
        var service = new FlightService(new RequestUtcDate(new FixedClock()));
        var first = await service.SearchAsync(Criteria());
        Assert.All(first, f =>
        {
            Assert.Equal("USD", f.Currency);
            Assert.True(f.Price > 0);
            Assert.True(f.ArrivalTime > f.DepartureTime);
        });
        var expected = first.Select(f => (f.Id, f.Price, f.DepartureTime)).ToArray();
        first[0].Price = -1;
        first[0].Currency = "AUD";
        first[0].Id = "changed";
        var second = await service.SearchAsync(Criteria());
        Assert.Equal(expected, second.Select(f => (f.Id, f.Price, f.DepartureTime)).ToArray());
        Assert.NotSame(first[0], second[0]);
        Assert.All(second, f => Assert.Equal("USD", f.Currency));
    }

    [Fact]
    public async Task CancellationIsHonoredEvenForNoMatches()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var criteria = Criteria();
        criteria.DepartureAirport = "ZZZ";
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new FlightService(new RequestUtcDate(new FixedClock())).SearchAsync(criteria, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
    }

    [Fact]
    public async Task RealServiceResultsReachControllerViewModel()
    {
        var controller = new FlightsController(new FlightService(new RequestUtcDate(new FixedClock())));
        var criteria = Criteria();
        var view = Assert.IsType<ViewResult>(await controller.Search(criteria, default));
        var model = Assert.IsType<SearchResultsViewModel>(view.Model);
        Assert.True(model.IsValidSearch);
        Assert.Same(criteria, model.Criteria);
        Assert.Equal(7, model.Flights.Count);
        Assert.Equal("SAMPLE-01", model.Flights[0].Id);
    }
}
