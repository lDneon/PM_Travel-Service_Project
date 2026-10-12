using System.Net;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Auzigo.Tests;

public class SearchContractMvcTests
{
    private sealed class RecordingService : IFlightService
    {
        public int Calls { get; private set; }
        public SearchCriteria? Criteria { get; private set; }
        public Task<IReadOnlyList<Flight>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            Criteria = criteria;
            return Task.FromResult<IReadOnlyList<Flight>>(Array.Empty<Flight>());
        }
    }

    private static WebApplicationFactory<Program> Factory(RecordingService service) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedClock());
                services.RemoveAll<IFlightService>();
                services.AddSingleton<IFlightService>(service);
                // Test-only endpoint exercises the holiday contract with real MVC binding.
                services.AddControllersWithViews().AddApplicationPart(typeof(HolidayContractTestController).Assembly);
            });
        });

    private const string Search = "/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2030-01-01";

    [Theory]
    [InlineData("", 200)]
    [InlineData("&TripType=OneWay&AdultCount=10&ChildCount=4", 200)]
    [InlineData("&TripType=0&ReturnDate=2031-01-01", 200)]
    [InlineData("&TripType=Roundtrip&ReturnDate=2030-01-01", 501)]
    [InlineData("&TripType=1&ReturnDate=2031-01-01&AdultCount=10&ChildCount=4", 501)]
    [InlineData("&TripType=Roundtrip", 400)]
    [InlineData("&TripType=Roundtrip&ReturnDate=2030-01-02&AdultCount=0", 400)]
    [InlineData("&TripType=Roundtrip&ReturnDate=2030-01-02&ChildCount=5", 400)]
    [InlineData("&TripType=Roundtrip&ReturnDate=2031-01-02", 400)]
    [InlineData("&TripType=Roundtrip&ReturnDate=2029-12-31", 400)]
    [InlineData("&TripType=Unknown", 400)]
    [InlineData("&TripType=2", 400)]
    [InlineData("&TripType=-1", 400)]
    [InlineData("&TripType=", 400)]
    [InlineData("&AdultCount=0", 400)]
    [InlineData("&AdultCount=-1", 400)]
    [InlineData("&AdultCount=11", 400)]
    [InlineData("&AdultCount=abc", 400)]
    [InlineData("&AdultCount=", 400)]
    [InlineData("&AdultCount=2147483648", 400)]
    [InlineData("&ChildCount=-1", 400)]
    [InlineData("&ChildCount=5", 400)]
    [InlineData("&ChildCount=abc", 400)]
    [InlineData("&ReturnDate=invalid", 400)]
    [InlineData("&ReturnDate=2029-12-31", 400)]
    [InlineData("&ReturnDate=2031-01-02", 400)]
    public async Task InputsAreValidatedBeforeExecution(string query, int status)
    {
        var service = new RecordingService();
        await using var factory = Factory(service);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var response = await client.GetAsync(Search + query);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(status == 200 ? 1 : 0, service.Calls);
        var body = await response.Content.ReadAsStringAsync();
        if (status == 501)
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
            Assert.Contains("Round-trip itinerary execution is not yet available.", body);
            Assert.DoesNotContain("matching sample flights", body);
        }
        if (status == 400)
        {
            Assert.Contains("Search was not performed.", body);
            Assert.Contains("validation-summary-errors", body);
        }
        if (query == "")
        {
            Assert.Equal(TripType.OneWay, service.Criteria!.TripType);
            Assert.Equal(1, service.Criteria.AdultCount);
            Assert.Equal(0, service.Criteria.ChildCount);
        }
    }

    [Theory]
    [InlineData("OneWay")]
    [InlineData("Roundtrip")]
    public async Task ReturnBeforeDepartureReturns400(string tripType)
    {
        var service = new RecordingService();
        await using var factory = Factory(service);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var response = await client.GetAsync(Search.Replace("2030-01-01", "2030-01-02") +
            "&ReturnDate=2030-01-01&TripType=" + tripType);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Return date cannot be earlier than departure date.", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, service.Calls);
    }

    [Theory]
    [InlineData(1, 0, 200)]
    [InlineData(4, 4, 200)]
    [InlineData(5, 0, 400)]
    [InlineData(10, 0, 400)]
    [InlineData(0, 0, 400)]
    [InlineData(1, -1, 400)]
    [InlineData(1, 5, 400)]
    public async Task HolidayBindingUsesItsOwnLimits(int adults, int children, int status)
    {
        var service = new RecordingService();
        await using var factory = Factory(service);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var response = await client.GetAsync(Search.Replace("/Flights/Search", "/_tests/holiday-contract") +
            $"&AdultCount={adults}&ChildCount={children}");
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(0, service.Calls);
    }
}

// Discovered only by factories that explicitly add this test assembly.
// No holiday route or holiday execution is added to the production application.
[Route("_tests/holiday-contract")]
public class HolidayContractTestController : Controller
{
    [HttpGet]
    public IActionResult Validate([FromQuery] HolidaySearchCriteria criteria) =>
        ModelState.IsValid ? Ok() : ValidationProblem(ModelState);
}
