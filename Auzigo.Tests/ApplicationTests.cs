using System.Net;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Auzigo.Tests;

public class ApplicationTests
{
    private static WebApplicationFactory<Program> Factory(string environment = "Production", TimeProvider? clock = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock ?? new FixedClock());
                services.Configure<HttpsRedirectionOptions>(options => options.HttpsPort = 443);
            });
        });

    private static HttpClient Client(WebApplicationFactory<Program> factory, string scheme = "https") =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(scheme + "://auzigo.example"), AllowAutoRedirect = false
        });

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/Index")]
    [InlineData("/Account/Login")]
    public async Task ApplicationStartsAndMvcRoutesRender(string path)
    {
        await using var factory = Factory();
        using var client = Client(factory);
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("text/html", response.Content.Headers.ContentType!.ToString());
    }

    [Fact]
    public async Task DependencyInjectionUsesScopedSampleService()
    {
        await using var factory = Factory();
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        var service = first.ServiceProvider.GetRequiredService<IFlightService>();
        Assert.IsType<FlightService>(service);
        Assert.Same(service, first.ServiceProvider.GetRequiredService<IFlightService>());
        Assert.NotSame(service, second.ServiceProvider.GetRequiredService<IFlightService>());
    }

    [Fact]
    public async Task ValidSearchUsesInjectedClockAndDisplaysSampleNotice()
    {
        await using var factory = Factory();
        using var client = Client(factory);
        var response = await client.GetAsync("/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2030-01-01");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Found 7 matching sample flights.", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("2028-02-28T23:59:59Z", 0, 200, 7)]
    [InlineData("2028-02-28T23:59:59Z", 1, 200, 1)]
    [InlineData("2030-12-31T23:59:59Z", 1, 200, 1)]
    [InlineData("2040-06-30T00:00:00Z", 0, 200, 7)]
    [InlineData("2040-06-30T00:00:00Z", 365, 200, 0)]
    [InlineData("2040-06-30T00:00:00Z", -1, 400, 0)]
    [InlineData("2040-06-30T00:00:00Z", 366, 400, 0)]
    public async Task MvcValidationAndSampleDatesUseSameClock(string instant, int days, int status, int count)
    {
        var now = DateTimeOffset.Parse(instant, System.Globalization.CultureInfo.InvariantCulture);
        await using var factory = Factory(clock: new FixedClock(now));
        using var client = Client(factory);
        var date = DateOnly.FromDateTime(now.UtcDateTime).AddDays(days)
            .ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var response = await client.GetAsync("/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=" + date + "&ReturnDate=" + date);
        Assert.Equal(status, (int)response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains(status == 200 ? $"Found {count} matching sample flights." : "Search was not performed.", html);
    }

    private sealed class AdvancingClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public int Reads { get; private set; }
        public override DateTimeOffset GetUtcNow()
        {
            Reads++;
            return Now;
        }
    }

    // Action filters run after MVC model binding/validation, before the action.
    private sealed class CrossMidnightFilter(AdvancingClock clock) : ActionFilterAttribute
    {
        public bool? ValidationWasValid { get; private set; }
        public DateOnly? DateBeforeAdvance { get; private set; }
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            ValidationWasValid = context.ModelState.IsValid;
            DateBeforeAdvance = context.HttpContext.RequestServices
                .GetRequiredService<RequestUtcDate>().Today;
            clock.Now = clock.Now.AddSeconds(2);
        }
    }

    [Theory]
    [InlineData("2028-02-28T23:59:59Z", 0, 200, 7)]
    [InlineData("2028-02-29T23:59:59Z", 0, 200, 7)]
    [InlineData("2030-12-31T23:59:59Z", 0, 200, 7)]
    [InlineData("2030-12-31T23:59:59Z", 1, 200, 1)]
    [InlineData("2030-12-31T23:59:59Z", 365, 200, 0)]
    [InlineData("2030-12-31T23:59:59Z", 366, 400, 0)]
    [InlineData("2030-12-31T23:59:59Z", -1, 400, 0)]
    public async Task ValidationAndSearchShareOriginalRequestDateAcrossMidnight(
        string instant, int days, int status, int count)
    {
        var start = DateTimeOffset.Parse(instant, System.Globalization.CultureInfo.InvariantCulture);
        var clock = new AdvancingClock(start);
        var filter = new CrossMidnightFilter(clock);
        await using var factory = Factory(clock: clock).WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.Configure<MvcOptions>(options => options.Filters.Add(filter))));
        using var client = Client(factory);
        var originalDate = DateOnly.FromDateTime(start.UtcDateTime);
        var date = originalDate.AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var response = await client.GetAsync("/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=" + date + "&ReturnDate=" + date);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(status == 200, filter.ValidationWasValid);
        Assert.Equal(originalDate, filter.DateBeforeAdvance);
        Assert.Equal(originalDate.AddDays(1), DateOnly.FromDateTime(clock.Now.UtcDateTime));
        Assert.Equal(1, clock.Reads);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains(status == 200 ? $"Found {count} matching sample flights." : "Search was not performed.", html);

        // A separate HTTP request must capture the new date, not reuse the prior scope.
        var nextDate = originalDate.AddDays(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var nextResponse = await client.GetAsync("/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=" + nextDate);
        Assert.Equal(HttpStatusCode.OK, nextResponse.StatusCode);
        Assert.Contains("Found 7 matching sample flights.", await nextResponse.Content.ReadAsStringAsync());
        Assert.Equal(originalDate.AddDays(1), filter.DateBeforeAdvance);
        Assert.Equal(2, clock.Reads);
    }

    [Fact]
    public async Task InvalidRawValuesArePreservedEncodedAndNotSuccessful()
    {
        await using var factory = Factory();
        using var client = Client(factory);
        var response = await client.GetAsync("/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=not-a-date&Budget=oops&PreferredAirline=%3Cscript%3Ealert(1)%3C%2Fscript%3E");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Search was not performed.", html);
        Assert.Contains("not-a-date", html);
        Assert.Contains("oops", html);
        Assert.Contains("value=\"SYD\"", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.DoesNotContain("Criteria accepted.", html);
        Assert.Contains("validation-summary-errors", html);
    }

    [Theory]
    [InlineData("/Flights/Search")]
    [InlineData("/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2031-01-02")]
    [InlineData("/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2030-01-01&MaximumStops=5")]
    public async Task InvalidRequestsReturn400(string path)
    {
        await using var factory = Factory();
        using var client = Client(factory);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task ProductionRedirectsHttpAndAddsHstsToHttps()
    {
        await using var factory = Factory();
        using var http = Client(factory, "http");
        var redirect = await http.GetAsync("/");
        Assert.Equal(HttpStatusCode.TemporaryRedirect, redirect.StatusCode);
        Assert.Equal("https", redirect.Headers.Location!.Scheme);
        using var https = Client(factory);
        var response = await https.GetAsync("/");
        Assert.Contains("max-age=2592000", response.Headers.GetValues("Strict-Transport-Security"));
    }

    [Fact]
    public async Task DevelopmentDoesNotEmitHsts()
    {
        await using var factory = Factory("Development");
        using var client = Client(factory);
        Assert.False((await client.GetAsync("/")).Headers.Contains("Strict-Transport-Security"));
    }

    private sealed class FailingService : IFlightService
    {
        public Task<IReadOnlyList<Flight>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("sensitive-provider-details");
    }

    [Fact]
    public async Task ProviderFailureProducesSafe500NotEmptySuccess()
    {
        await using var factory = Factory().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IFlightService>();
            services.AddScoped<IFlightService, FailingService>();
        }));
        using var client = Client(factory);
        var response = await client.GetAsync("/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2030-01-01");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("sensitive-provider-details", html);
        Assert.DoesNotContain("Criteria accepted.", html);
        Assert.Contains("An error occurred", html);
    }
}
