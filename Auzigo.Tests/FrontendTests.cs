using System.Net;
using System.Text.RegularExpressions;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Auzigo.Tests;

public class FrontendTests
{
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }

    private sealed class CapturingFlights : IFlightService
    {
        public SearchCriteria? Criteria { get; private set; }
        public Task<IReadOnlyList<Flight>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default)
        {
            Criteria = criteria;
            return Task.FromResult<IReadOnlyList<Flight>>([]);
        }
    }

    private static WebApplicationFactory<Program> Factory(CapturingFlights? flights = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new Clock());
            if (flights is not null)
            {
                services.RemoveAll<IFlightService>();
                services.AddSingleton<IFlightService>(flights);
            }
        }));

    private static HttpClient Client(WebApplicationFactory<Program> factory) => factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/Index")]
    public async Task HomepageHasOneDocumentAndDistinctContractForms(string route)
    {
        await using var factory = Factory();
        using var client = Client(factory);
        var html = await client.GetStringAsync(route);
        foreach (var tag in new[] { "html", "head", "body", "main", "footer" })
            Assert.Single(Regex.Matches(html, $@"<{tag}(?:\s|>)", RegexOptions.IgnoreCase));
        Assert.Contains("/css/home.css", html);
        Assert.Contains("/js/home.js", html);
        Assert.DoesNotContain("samplesite.css", html);
        Assert.DoesNotContain("href=\"#\"", html);
        var forms = Regex.Matches(html, "<form[^>]*>.*?</form>", RegexOptions.Singleline);
        Assert.Equal(2, forms.Count);
        Assert.Contains("action=\"/Flights/Search\"", forms[0].Value);
        Assert.Contains("method=\"get\"", forms[0].Value);
        Assert.Contains("action=\"/api/holiday-recommendations\"", forms[1].Value);
        foreach (Match form in forms)
        {
            foreach (var name in new[] { "DepartureAirport", "DestinationAirport", "DepartureDate", "AdultCount", "ChildCount", "TripType", "Budget", "PreferredAirline", "MaximumStops" })
                Assert.Single(Regex.Matches(form.Value, $"name=\"{name}\""));
            Assert.Contains("value=\"Roundtrip\" disabled", form.Value);
        }
        var destination = Regex.Match(forms[1].Value, "<input[^>]*name=\"DestinationAirport\"[^>]*>").Value;
        Assert.DoesNotContain("required", destination);
        Assert.Contains("max=\"10\"", forms[0].Value);
        Assert.Contains("max=\"4\"", forms[1].Value);
        var ids = Regex.Matches(html, " id=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        foreach (Match label in Regex.Matches(html, "<label for=\"([^\"]+)\""))
            Assert.Contains(label.Groups[1].Value, ids);
    }

    [Fact]
    public async Task RenderedFlightFormNamesBindToExistingSearchContract()
    {
        var service = new CapturingFlights();
        await using var factory = Factory(service);
        using var client = Client(factory);
        var html = await client.GetStringAsync("/");
        var form = Regex.Match(html, "<form id=\"flight-form\".*?</form>", RegexOptions.Singleline).Value;
        var action = Regex.Match(form, "action=\"([^\"]+)\"").Groups[1].Value;
        var values = new Dictionary<string, string>
        {
            ["DepartureAirport"] = "SYD", ["DestinationAirport"] = "LAX", ["DepartureDate"] = "2030-01-01",
            ["AdultCount"] = "3", ["ChildCount"] = "2", ["TripType"] = "OneWay", ["Budget"] = "1500.25",
            ["PreferredAirline"] = "Test Airline", ["MaximumStops"] = "0"
        };
        var fields = Regex.Matches(form, "<(?:input|select)\\b[^>]*>")
            .Where(m => !Regex.IsMatch(m.Value, "\\sdisabled(?:[=\\s>])"))
            .Select(m => Regex.Match(m.Value, "name=\"([^\"]+)\"").Groups[1].Value)
            .Where(name => name.Length > 0);
        var query = string.Join("&", fields.Select(name => name + "=" + Uri.EscapeDataString(values[name])));
        var response = await client.GetAsync(action + "?" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("No sample flights matched", await response.Content.ReadAsStringAsync());
        var criteria = Assert.IsType<SearchCriteria>(service.Criteria);
        Assert.Equal("SYD", criteria.DepartureAirport);
        Assert.Equal("LAX", criteria.DestinationAirport);
        Assert.Equal(new DateOnly(2030, 1, 1), criteria.DepartureDate);
        Assert.Equal(3, criteria.AdultCount);
        Assert.Equal(2, criteria.ChildCount);
        Assert.Equal(TripType.OneWay, criteria.TripType);
        Assert.Equal(1500.25m, criteria.Budget);
        Assert.Equal("Test Airline", criteria.PreferredAirline);
        Assert.Equal(0, criteria.MaximumStops);
    }

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("/Home/Privacy")]
    [InlineData("/Home/Error")]
    [InlineData("/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2030-01-01")]
    public async Task OtherPagesDoNotLoadHomepageStylesOrScripts(string route)
    {
        await using var factory = Factory();
        using var client = Client(factory);
        var html = await client.GetStringAsync(route);
        Assert.DoesNotContain("/css/home.css", html);
        Assert.DoesNotContain("/js/home.js", html);
        Assert.Contains("navbar-brand", html);
        Assert.Contains("/css/site.css", html);
    }

    [Fact]
    public async Task HolidayFormRoutePreservesProductionUnavailability()
    {
        await using var factory = Factory();
        using var client = Client(factory);
        var html = await client.GetStringAsync("/");
        var form = Regex.Match(html, "<form id=\"holiday-form\".*?</form>", RegexOptions.Singleline).Value;
        var action = Regex.Match(form, "action=\"([^\"]+)\"").Groups[1].Value;
        var response = await client.GetAsync(action + "?DepartureAirport=SYD&DepartureDate=2030-01-01&TripType=OneWay&AdultCount=1&ChildCount=0");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}
