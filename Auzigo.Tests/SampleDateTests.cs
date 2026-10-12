using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Auzigo.Tests;

public class SampleDateTests
{
    [Theory]
    [InlineData("2028-02-28T23:59:59Z")]
    [InlineData("2028-02-29T00:00:00Z")]
    [InlineData("2030-12-31T23:59:59Z")]
    [InlineData("2031-01-01T00:00:00Z")]
    [InlineData("2040-06-30T23:59:59Z")]
    [InlineData("2030-01-01T00:30:00+14:00")]
    [InlineData("2030-12-31T23:30:00-10:00")]
    public async Task SamplesFollowUtcClockAcrossCalendarBoundaries(string instant)
    {
        var now = DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
        var clock = new FixedClock(now);
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var service = new FlightService(new RequestUtcDate(clock));
        using var services = new ServiceCollection().AddSingleton<TimeProvider>(clock).BuildServiceProvider();

        foreach (var (offset, count) in new[] { (0, 7), (1, 1), (2, 0), (365, 0) })
        {
            var criteria = SearchCriteriaTests.Valid();
            criteria.DepartureDate = today.AddDays(offset);
            Assert.True(Validator.TryValidateObject(criteria, new ValidationContext(criteria, services, null),
                new List<ValidationResult>(), true));
            var flights = await service.SearchAsync(criteria);
            Assert.Equal(count, flights.Count);
            Assert.All(flights, flight =>
            {
                Assert.Equal(criteria.DepartureDate, DateOnly.FromDateTime(flight.DepartureTime.DateTime));
                Assert.True(flight.ArrivalTime > flight.DepartureTime);
                Assert.Equal("USD", flight.Currency);
            });
        }
    }

    private sealed class CallbackClock(Func<DateTimeOffset> read) : TimeProvider
    {
        public int Reads { get; private set; }
        public override DateTimeOffset GetUtcNow()
        {
            Reads++;
            return read();
        }
    }

    [Fact]
    public async Task SnapshotRemainsStableAndNewRequestSeesRollover()
    {
        var now = new DateTimeOffset(2030, 12, 31, 23, 59, 59, TimeSpan.Zero);
        var clock = new CallbackClock(() => now);
        var service = new FlightService(new RequestUtcDate(clock));
        var criteria = SearchCriteriaTests.Valid();
        criteria.DepartureDate = new DateOnly(2030, 12, 31);
        Assert.Equal(7, (await service.SearchAsync(criteria)).Count);
        Assert.Equal(1, clock.Reads);
        now = now.AddSeconds(1);
        Assert.Equal(7, (await service.SearchAsync(criteria)).Count);
        Assert.Equal(1, clock.Reads);
        var nextRequest = new FlightService(new RequestUtcDate(clock));
        Assert.Empty(await nextRequest.SearchAsync(criteria));
        Assert.Equal(2, clock.Reads);
        criteria.DepartureDate = new DateOnly(2031, 1, 1);
        Assert.Equal(7, (await nextRequest.SearchAsync(criteria)).Count);
        Assert.Equal(2, clock.Reads);
    }

    [Fact]
    public async Task PreCancelledRequestDoesNotReadClock()
    {
        var clock = new CallbackClock(() => throw new InvalidOperationException("Clock should not be read"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new FlightService(new RequestUtcDate(clock)).SearchAsync(SearchCriteriaTests.Valid(), cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, clock.Reads);
    }

    [Theory]
    [InlineData("SYD")]
    [InlineData("ZZZ")]
    public async Task CancellationAfterEntryCheckIsPropagatedWithoutPartialResults(string origin)
    {
        using var cancellation = new CancellationTokenSource();
        var clock = new CallbackClock(() =>
        {
            cancellation.Cancel();
            return new FixedClock().GetUtcNow();
        });
        var criteria = SearchCriteriaTests.Valid();
        criteria.DepartureAirport = origin;
        var service = new FlightService(new RequestUtcDate(clock));
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.SearchAsync(criteria, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        // Cancellation belongs to the request, not the service instance.
        var results = await service.SearchAsync(criteria);
        Assert.Equal(origin == "SYD" ? 7 : 0, results.Count);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("tr-TR")]
    [InlineData("fr-FR")]
    public async Task FilteringAndTieOrderingDoNotDependOnCulture(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            var criteria = SearchCriteriaTests.Valid();
            criteria.DepartureAirport = "syd";
            criteria.DestinationAirport = "lax";
            criteria.PreferredAirline = "SAMPLE PACIFIC";
            criteria.Budget = 900m;
            criteria.MaximumStops = 1;
            var flights = await new FlightService(new RequestUtcDate(new FixedClock())).SearchAsync(criteria);
            Assert.Equal(new[] { "SAMPLE-02", "SAMPLE-03", "SAMPLE-04" }, flights.Select(f => f.Id));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
