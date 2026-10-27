using System.Net;
using Auzigo.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Auzigo.Tests;

public sealed class SqliteFlightMvcTests
{
    private sealed class Clock:TimeProvider
    {public override DateTimeOffset GetUtcNow()=>new(2026,10,27,12,0,0,TimeSpan.Zero);}
    private static WebApplicationFactory<Program> Host(FlightDatabase db,bool replace=true)=>new WebApplicationFactory<Program>().WithWebHostBuilder(b=>
    {
        b.UseEnvironment("Production");b.ConfigureServices(s=>
        {
            s.RemoveAll<TimeProvider>();s.AddSingleton<TimeProvider>(new Clock());
            s.Configure<HttpsRedirectionOptions>(o=>o.HttpsPort=443);
            if(replace){s.RemoveAll<IFlightService>();s.AddScoped<IFlightService>(_=>db.Service);}
        });
    });
    private static HttpClient Client(WebApplicationFactory<Program> host)=>host.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private const string Search="/Flights/Search?DepartureAirport=SYD&DestinationAirport=LAX&DepartureDate=2026-12-20";

    [Fact]
    public async Task SqliteResultsReachExistingRazorViewOnlyThroughTestOverride()
    {
        using var db=new FlightDatabase();await using var host=Host(db);using var client=Client(host);
        var response=await client.GetAsync(Search);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html=await response.Content.ReadAsStringAsync();Assert.Contains("1385.00 USD",html);Assert.DoesNotContain("5200.00 USD",html);
    }
    [Fact]
    public async Task EmptySearchRemains200()
    {
        using var db=new FlightDatabase();await using var host=Host(db);using var client=Client(host);
        var response=await client.GetAsync(Search+"&Budget=1");Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Contains("No sample flights matched",await response.Content.ReadAsStringAsync());
    }
    [Theory]
    [InlineData("/Flights/Search",400)]
    [InlineData(Search+"&TripType=Roundtrip&ReturnDate=2026-12-21",501)]
    public async Task ValidationAndRoundtripDoNotAccessDatabase(string path,int status)
    {
        using var db=new FlightDatabase();File.Delete(db.Path);await using var host=Host(db);using var client=Client(host);
        Assert.Equal(status,(int)(await client.GetAsync(path)).StatusCode);Assert.False(File.Exists(db.Path));
    }
    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task MissingDatabaseOrUnrelatedMalformedItineraryProducesSafe500(bool malformed)
    {
        using var db=new FlightDatabase();
        if(malformed)db.Write("DELETE FROM FlightSegment WHERE FlightID=4");else File.Delete(db.Path);
        await using var host=Host(db);using var client=Client(host);var response=await client.GetAsync(Search);
        Assert.Equal(HttpStatusCode.InternalServerError,response.StatusCode);var html=await response.Content.ReadAsStringAsync();
        Assert.Contains("An error occurred",html);Assert.DoesNotContain(db.Path,html);Assert.DoesNotContain("Malformed SQLite",html);
        Assert.DoesNotContain("Criteria accepted.",html);
    }
    [Fact]
    public async Task DatabaseTextIsHtmlEncoded()
    {
        using var db=new FlightDatabase();db.Write("UPDATE Airline SET AirlineName='<script>alert(1)</script>' WHERE AirlineID=1");
        await using var host=Host(db);using var client=Client(host);var html=await client.GetStringAsync(Search);
        Assert.Contains("&lt;script&gt;",html);Assert.DoesNotContain("<script>alert(1)</script>",html);
    }
    [Fact]
    public async Task HolidayRecommendationsRemainUnavailableWithSqliteTestOverride()
    {
        using var db=new FlightDatabase();await using var host=Host(db);using var client=Client(host);
        var response=await client.GetAsync("/api/holiday-recommendations?DepartureAirport=SYD&DepartureDate=2026-12-20");
        Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);
    }
    [Fact]
    public async Task DefaultProductionServiceRemainsSample()
    {
        using var db=new FlightDatabase();await using var host=Host(db,false);
        using var scope=host.Services.CreateScope();Assert.IsType<FlightService>(scope.ServiceProvider.GetRequiredService<IFlightService>());
        Assert.IsType<UnavailableHolidayRecommendationProvider>(scope.ServiceProvider.GetRequiredService<IHolidayRecommendationProvider>());
    }
}
