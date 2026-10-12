using System.Net;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Auzigo.Tests;

public class ApplicationTests
{
    private static WebApplicationFactory<Program> Factory(string environment = "Production") =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedClock());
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
        Assert.Contains("Found 0 matching sample flights.", await response.Content.ReadAsStringAsync());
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
