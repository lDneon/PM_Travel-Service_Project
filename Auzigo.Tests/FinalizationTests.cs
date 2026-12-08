using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Auzigo.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Auzigo.Tests;

public sealed class FinalizationTests
{
    private sealed class Clock : TimeProvider
    { public override DateTimeOffset GetUtcNow() => new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero); }

    private static WebApplicationFactory<Program> Host() => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Production");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new Clock());
        });
    });
    private static HttpClient Client(WebApplicationFactory<Program> host) => host.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });

    [Theory]
    [InlineData("/Footer/AboutUs")]
    [InlineData("/Footer/Mission")]
    [InlineData("/Footer/ContactUs")]
    [InlineData("/Footer/Careers")]
    [InlineData("/Footer/Help")]
    [InlineData("/Account/SignUp")]
    [InlineData("/Account/ForgotPassword")]
    [InlineData("/Account/Account")]
    [InlineData("/Home/HolidayDestination")]
    public async Task SupportingPagesRenderOneAccessibleDocument(string route)
    {
        using var host = Host(); using var client = Client(host);
        var html = await client.GetStringAsync(route);
        foreach (var tag in new[] { "html", "head", "body", "main", "footer" })
            Assert.Single(Regex.Matches(html, $@"<{tag}(?:\s|>)", RegexOptions.IgnoreCase));
        Assert.Contains("name=\"viewport\"", html);
        Assert.Contains("/css/site.css", html);
        Assert.Contains("id=\"main-content\"", html);
        Assert.DoesNotContain("type=\"password\"", html);
    }

    [Theory]
    [InlineData("/Account/Account")]
    [InlineData("/Account/Login")]
    [InlineData("/Account/SignUp")]
    [InlineData("/Account/ForgotPassword")]
    public async Task UnimplementedAccountRoutesDoNotAcceptCredentials(string route)
    {
        using var host = Host(); using var client = Client(host);
        using var body = new FormUrlEncodedContent(new Dictionary<string,string> { ["username"]="test", ["password"]="not-a-real-password" });
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PostAsync(route, body)).StatusCode);
    }

    [Fact]
    public async Task HolidayPageSubmitsOptionalDestinationToRecommendationEndpoint()
    {
        using var host = Host(); using var client = Client(host);
        var html = await client.GetStringAsync("/Home/HolidayDestination");
        var form = Regex.Match(html, "<form id=\"holiday-form\".*?</form>", RegexOptions.Singleline).Value;
        Assert.Contains("action=\"/api/holiday-recommendations\"", form);
        var destination = Regex.Match(form, "<input[^>]*name=\"DestinationAirport\"[^>]*>").Value;
        Assert.NotEmpty(destination);
        Assert.DoesNotContain("required", destination);
        Assert.DoesNotContain("id=\"flight-form\"", html);
    }

    [Fact]
    public async Task SqliteCanBeActivatedExplicitlyAndRendersStoredFares()
    {
        using var db = new FlightDatabase();
        using var host = Host().WithWebHostBuilder(builder => builder.UseSetting("Flights:Provider", "Sqlite").UseSetting("Sqlite:DatabasePath", db.Path));
        using var client = Client(host);
        using var scope = host.Services.CreateScope();
        Assert.IsType<SqliteFlightService>(scope.ServiceProvider.GetRequiredService<IFlightService>());
        var html = await client.GetStringAsync("/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2026-12-20");
        Assert.Contains("1385.00 USD", html);
        Assert.Contains("Stored fares", html);
        Assert.DoesNotContain("5200.00 USD", html);
    }

    private sealed class JsonHandler(string content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") });
    }
    private static WebApplicationFactory<Program> ApiHost(string payload) => Host().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
    {
        services.RemoveAll<FlightApiClient>();
        services.AddSingleton<FlightApiClient>(sp => new FlightApiClient(
            new HttpClient(new JsonHandler(payload)) { BaseAddress = new Uri("https://provider.invalid/") },
            sp.GetRequiredService<IMemoryCache>(),
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["FlightApi:Key"]="test-only" }).Build()));
    }));

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    public async Task InvalidLivePayloadProducesRecoverableMessage(string payload)
    {
        using var host = ApiHost(payload); using var client = Client(host);
        var response = await client.GetAsync("/FlightsApi/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2026-12-20");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("role=\"alert\"", html);
        Assert.Contains("Explore demo flights", html);
        Assert.DoesNotContain("test-only", html);
    }

    private const string Offer = """
    {"places":[{"id":1,"display_code":"SYD"},{"id":2,"display_code":"LAX"}],
     "carriers":[{"id":1,"name":"Test Air"}],
     "legs":[{"id":1,"origin_place_id":1,"destination_place_id":2,"marketing_carrier_ids":[1],"departure":"2026-12-20T10:00:00","arrival":"2026-12-20T15:00:00","stop_count":0}],
     "itineraries":[{"leg_ids":[1],"pricing_options":[{"price":{"amount":1200},"items":[{"url":"javascript:alert(1)"}]}]}]}
    """;

    [Fact]
    public async Task LiveOfferRendersButUnsafeBookingSchemeIsNotLinked()
    {
        using var host = ApiHost(Offer); using var client = Client(host);
        var html = await client.GetStringAsync("/FlightsApi/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2026-12-20");
        Assert.Contains("1200.00 USD", html);
        Assert.Contains("Test Air", html);
        Assert.DoesNotContain("javascript:", html);
    }

    [Fact]
    public async Task OneWayOfferCannotMasqueradeAsRoundtrip()
    {
        using var host = ApiHost(Offer); using var client = Client(host);
        var html = await client.GetStringAsync("/FlightsApi/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2026-12-20&TripType=Roundtrip&ReturnDate=2026-12-29");
        Assert.DoesNotContain("1200.00 USD", html);
        Assert.Contains("No live flights matched", html);
    }
}
