using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using Auzigo.Controllers;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Auzigo.Tests;

public class HolidayRecommendationTests
{
    private static HolidayRecommendationRequest Valid() => new()
    {
        DepartureAirport = "SYD", DepartureDate = new DateOnly(2030, 1, 1)
    };

    private sealed class Provider : IHolidayRecommendationProvider
    {
        public int Calls;
        public HolidayRecommendationRequest? Request;
        public DateOnly Date;
        public CancellationToken Token;
        public IReadOnlyList<HolidayRecommendation> Results = Array.Empty<HolidayRecommendation>();
        public Func<CancellationToken, Task<IReadOnlyList<HolidayRecommendation>>>? Run;
        public Task<IReadOnlyList<HolidayRecommendation>> FindAsync(
            HolidayRecommendationRequest request, DateOnly date, CancellationToken cancellationToken = default)
        {
            Calls++;
            Request = request;
            Date = date;
            Token = cancellationToken;
            return Run?.Invoke(cancellationToken) ?? Task.FromResult(Results);
        }
    }

    private static WebApplicationFactory<Program> Factory(Provider? provider = null, TimeProvider? clock = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock ?? new FixedClock());
                if (provider is not null)
                {
                    services.RemoveAll<IHolidayRecommendationProvider>();
                    services.AddSingleton<IHolidayRecommendationProvider>(provider);
                }
            });
        });

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private const string Url = "/api/holiday-recommendations?DepartureAirport=SYD&DepartureDate=2030-01-01";

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("LAX", true)]
    [InlineData("lax", true)]
    [InlineData("ZZZ", true)] // Format only, not airport existence.
    [InlineData("SYD", false)]
    [InlineData("AB", false)]
    [InlineData("ABC1", false)]
    public void DestinationIsOptionalOnlyForDiscovery(string? destination, bool valid)
    {
        var request = Valid();
        request.DestinationAirport = destination;
        using var services = new ServiceCollection().AddSingleton<TimeProvider>(new FixedClock())
            .AddScoped<RequestUtcDate>().BuildServiceProvider();
        var errors = new List<ValidationResult>();
        Assert.Equal(valid, Validator.TryValidateObject(request, new ValidationContext(request, services, null), errors, true));
        var regular = SearchCriteriaTests.Valid();
        regular.DestinationAirport = "";
        Assert.False(Validator.TryValidateObject(regular, new ValidationContext(regular, services, null),
            new List<ValidationResult>(), true));
    }

    [Theory]
    [InlineData("", 200)]
    [InlineData("&DestinationAirport=LAX", 200)]
    [InlineData("&AdultCount=4&ChildCount=4", 200)]
    [InlineData("&ReturnDate=2031-01-01", 200)]
    [InlineData("&AdultCount=0", 400)]
    [InlineData("&AdultCount=5", 400)]
    [InlineData("&AdultCount=ten", 400)]
    [InlineData("&ChildCount=-1", 400)]
    [InlineData("&ChildCount=5", 400)]
    [InlineData("&DestinationAirport=SYD", 400)]
    [InlineData("&DestinationAirport=NO", 400)]
    [InlineData("&TripType=99", 400)]
    [InlineData("&TripType=invalid", 400)]
    [InlineData("&ReturnDate=2029-12-31", 400)]
    [InlineData("&ReturnDate=2031-01-02", 400)]
    [InlineData("&ReturnDate=invalid", 400)]
    [InlineData("&Budget=0", 400)]
    [InlineData("&MaximumStops=5", 400)]
    [InlineData("&TripType=Roundtrip", 400)]
    [InlineData("&TripType=Roundtrip&ReturnDate=2030-01-01", 501)]
    [InlineData("&TripType=Roundtrip&ReturnDate=2030-01-01&AdultCount=5", 400)]
    public async Task MvcValidatesBeforeProviderAndRoundtripGate(string query, int status)
    {
        var provider = new Provider();
        await using var factory = Factory(provider);
        using var client = Client(factory);
        var response = await client.GetAsync(Url + query);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(status == 200 ? 1 : 0, provider.Calls);
        if (status == 200)
        {
            var body = await response.Content.ReadFromJsonAsync<HolidayRecommendationResponse>();
            Assert.Empty(body!.Recommendations);
            if (query == "") Assert.Null(provider.Request!.DestinationAirport);
        }
        else
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
            Assert.DoesNotContain("recommendations\":", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("2029-12-31", 400)]
    [InlineData("2030-01-01", 200)]
    [InlineData("2031-01-01", 200)]
    [InlineData("2031-01-02", 400)]
    [InlineData("invalid", 400)]
    public async Task DepartureWindowRemainsInclusive(string date, int status)
    {
        await using var factory = Factory(new Provider());
        using var client = Client(factory);
        Assert.Equal(status, (int)(await client.GetAsync(Url.Replace("2030-01-01", date))).StatusCode);
    }

    [Fact]
    public async Task ReturnCannotPrecedeDepartureInsideWindow()
    {
        await using var factory = Factory(new Provider());
        using var client = Client(factory);
        var response = await client.GetAsync(Url.Replace("2030-01-01", "2030-01-02") + "&ReturnDate=2030-01-01");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Return date cannot be earlier", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RealRegistrationReportsUnavailableNotEmptyResults()
    {
        await using var factory = Factory();
        using var client = Client(factory);
        var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("not configured", await response.Content.ReadAsStringAsync());
        using var scope = factory.Services.CreateScope();
        Assert.IsType<HolidayRecommendationService>(scope.ServiceProvider.GetRequiredService<IHolidayRecommendationService>());
        Assert.IsType<UnavailableHolidayRecommendationProvider>(scope.ServiceProvider.GetRequiredService<IHolidayRecommendationProvider>());
    }

    [Fact]
    public async Task ProviderFailuresAreSafeAndNotEmptySuccess()
    {
        var provider = new Provider { Run = _ => throw new InvalidOperationException("secret-connection-details") };
        await using var factory = Factory(provider);
        using var client = Client(factory);
        var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Holiday recommendation search failed", body);
        Assert.DoesNotContain("secret-connection-details", body);
    }

    [Fact]
    public async Task ProviderTimeoutIs503()
    {
        var provider = new Provider { Run = _ => throw new OperationCanceledException("private-timeout-details") };
        await using var factory = Factory(provider);
        using var client = Client(factory);
        var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("private-timeout-details", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DiscoveryReturnsIndependentResultsOrderedByFareWithStableTies()
    {
        var time = new DateTimeOffset(2030, 1, 1, 10, 0, 0, TimeSpan.Zero);
        var provider = new Provider
        {
            Results = [
                new("b", "LAX", "Los Angeles", time, 200m),
                new("a", "LAX", "Los Angeles", time, 200m),
                new("c", "SFO", "San Francisco", time.AddHours(-1), 200m),
                new("d", "SFO", "San Francisco", time.AddHours(1), 100m)]
        };
        await using var factory = Factory(provider);
        using var client = Client(factory);
        var response = await client.GetAsync(Url + "&AdultCount=4&ChildCount=4&Budget=500&PreferredAirline=Example&MaximumStops=1");
        var result = await response.Content.ReadFromJsonAsync<HolidayRecommendationResponse>();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new[] { "d", "c", "a", "b" }, result!.Recommendations.Select(r => r.RecommendationId));
        Assert.All(result.Recommendations, r => Assert.Equal("USD", r.Currency));
        Assert.Equal(100m, result.Recommendations[0].BaseFareUsd); // No party/surcharge multiplication.
        Assert.Null(provider.Request!.DestinationAirport);
        Assert.Equal(500m, provider.Request.Budget);
        Assert.Equal("Example", provider.Request.PreferredAirline);
        Assert.Equal(1, provider.Request.MaximumStops);
        Assert.Equal(4, provider.Request.AdultCount);
        Assert.Equal(4, provider.Request.ChildCount);
    }

    [Fact]
    public async Task CancellationPropagatesThroughControllerServiceAndProvider()
    {
        using var cancellation = new CancellationTokenSource();
        var provider = new Provider { Run = token =>
        {
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<HolidayRecommendation>>(Array.Empty<HolidayRecommendation>());
        }};
        var service = new HolidayRecommendationService(provider, new RequestUtcDate(new FixedClock()));
        var controller = new HolidayRecommendationsController(service, NullLogger<HolidayRecommendationsController>.Instance);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => controller.Get(Valid(), cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(cancellation.Token, provider.Token);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task PreCancellationAndRoundtripDoNotReachProvider()
    {
        var provider = new Provider();
        var service = new HolidayRecommendationService(provider, new RequestUtcDate(new FixedClock()));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.RecommendAsync(Valid(), cancellation.Token));
        var request = Valid();
        request.TripType = TripType.Roundtrip;
        await Assert.ThrowsAsync<NotSupportedException>(() => service.RecommendAsync(request));
        await Assert.ThrowsAsync<ArgumentNullException>(() => service.RecommendAsync(null!));
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task CancellationAfterProviderCompletesDoesNotReturnPartialSuccess()
    {
        using var cancellation = new CancellationTokenSource();
        var provider = new Provider { Run = _ =>
        {
            cancellation.Cancel();
            return Task.FromResult<IReadOnlyList<HolidayRecommendation>>(Array.Empty<HolidayRecommendation>());
        }};
        var service = new HolidayRecommendationService(provider, new RequestUtcDate(new FixedClock()));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.RecommendAsync(Valid(), cancellation.Token));
    }

    private sealed class MovingClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now = now;
        public int Reads;
        public override DateTimeOffset GetUtcNow() { Reads++; return Now; }
    }

    private sealed class AdvanceAfterValidation(MovingClock clock) : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            Assert.True(context.ModelState.IsValid);
            clock.Now = clock.Now.AddSeconds(2);
        }
    }

    [Theory]
    [InlineData("2028-02-28")]
    [InlineData("2028-02-29")]
    [InlineData("2030-12-31")]
    public async Task HolidayProviderSharesValidationSnapshotAcrossMidnight(string date)
    {
        var today = DateOnly.ParseExact(date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var clock = new MovingClock(new DateTimeOffset(today.ToDateTime(new TimeOnly(23, 59, 59)), TimeSpan.Zero));
        var provider = new Provider();
        await using var factory = Factory(provider, clock).WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.Configure<MvcOptions>(
                options => options.Filters.Add(new AdvanceAfterValidation(clock)))));
        using var client = Client(factory);
        var response = await client.GetAsync(Url.Replace("2030-01-01", date) + "&ReturnDate=" + date);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(today, provider.Date);
        Assert.Equal(today.AddDays(1), DateOnly.FromDateTime(clock.Now.UtcDateTime));
        Assert.Equal(1, clock.Reads);
    }
}
