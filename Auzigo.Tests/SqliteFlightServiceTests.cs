using System.Globalization;
using Auzigo.Data.Sqlite;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.Data.Sqlite;

namespace Auzigo.Tests;

internal sealed class FlightDatabase : IDisposable
{
    internal string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "auzigo-b-" + Guid.NewGuid() + ".sqlite");
    internal ISqliteConnectionFactory Factory => new SqliteConnectionFactory(new SqliteDatabaseOptions { DatabasePath = Path, CommandTimeoutSeconds = 1 });
    internal SqliteFlightService Service => new(Factory);
    internal FlightDatabase()
    {
        using var stream = typeof(FlightDatabase).Assembly.GetManifestResourceStream("Auzigo.Tests.Sqlite.Seed.sql")!;
        using var reader = new StreamReader(stream);
        Write(SqliteSchemaCompatibility.ReadResource("Auzigo.Sqlite.Schema.sql") + "\n" +
            SqliteSchemaCompatibility.ReadResource("Auzigo.Sqlite.Indexes.sql") + "\n" + reader.ReadToEnd());
    }
    internal void Write(string sql)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path, Pooling = false }.ToString());
        c.Open(); using var cmd = c.CreateCommand(); cmd.CommandText = sql; cmd.ExecuteNonQuery();
    }
    internal static SearchCriteria Criteria() => new() { DepartureAirport = "SYD", DestinationAirport = "LAX", DepartureDate = new(2026, 12, 20) };
    public void Dispose()
    {
        File.Delete(Path);
        File.Delete(Path+"-wal"); File.Delete(Path+"-shm");
    }
}

public sealed class SqliteFlightServiceTests
{
    [Fact]
    public async Task ActualSeedsSelectEconomyUtcAndStableIds()
    {
        using var db = new FlightDatabase();
        var flight = Assert.Single(await db.Service.SearchAsync(FlightDatabase.Criteria()));
        Assert.Equal("auzigo:flight:1:economy", flight.Id); Assert.Equal(1385m, flight.Price);
        Assert.Equal("USD", flight.Currency); Assert.Equal(0, flight.Stops);
        Assert.Equal(new DateTimeOffset(2026,12,20,5,0,0,TimeSpan.Zero), flight.DepartureTime);
        Assert.Equal(new DateTimeOffset(2026,12,20,19,0,0,TimeSpan.Zero), flight.ArrivalTime);
        Assert.Equal("Qantas", flight.Airline);
    }

    [Theory]
    [InlineData("1384.999", 0)][InlineData("1385", 1)][InlineData("1385.001", 1)]
    [InlineData("79228162514264337593543950335", 1)]
    public async Task InclusiveBudgetWithoutRoundingOrOverflow(string budget, int count)
    {
        using var db = new FlightDatabase(); var criteria = FlightDatabase.Criteria();
        criteria.Budget = decimal.Parse(budget,CultureInfo.InvariantCulture);
        Assert.Equal(count,(await db.Service.SearchAsync(criteria)).Count);
    }

    [Theory]
    [InlineData(null,1)][InlineData("",1)][InlineData("   ",1)][InlineData("qAnTaS",1)]
    [InlineData("Qant",0)][InlineData(" Qantas ",0)][InlineData("' OR 1=1 --",0)]
    public async Task AirlineExactMatchingAndNoSqlInjection(string? airline,int count)
    {
        using var db = new FlightDatabase(); var criteria = FlightDatabase.Criteria(); criteria.PreferredAirline=airline;
        Assert.Equal(count,(await db.Service.SearchAsync(criteria)).Count);
    }

    [Fact]
    public async Task UnicodeAirlineComparisonUsesDotNetNotSqliteNoCase()
    {
        using var db = new FlightDatabase(); db.Write("UPDATE Airline SET AirlineName='Éclair' WHERE AirlineID=1");
        var criteria=FlightDatabase.Criteria(); criteria.PreferredAirline="éCLAIR";
        Assert.Single(await db.Service.SearchAsync(criteria)); criteria.PreferredAirline="Eclair";
        Assert.Empty(await db.Service.SearchAsync(criteria));
    }

    [Theory]
    [InlineData("syd","lax",20,1)][InlineData("SYD","LAX",21,0)]
    [InlineData("ZZZ","LAX",20,0)][InlineData("SYD","ZZZ",20,0)]
    public async Task AirportsAndDateMatchExactly(string origin,string destination,int day,int count)
    {
        using var db = new FlightDatabase();var c=FlightDatabase.Criteria();c.DepartureAirport=origin;c.DestinationAirport=destination;c.DepartureDate=new(2026,12,day);
        Assert.Equal(count,(await db.Service.SearchAsync(c)).Count);
    }

    [Theory]
    [InlineData(null,1)][InlineData(0,0)][InlineData(1,1)][InlineData(4,1)]
    public async Task OrderedSegmentsDetermineRouteStopsAndArrival(int? maxStops,int count)
    {
        using var db = new FlightDatabase();var c=FlightDatabase.Criteria();c.DestinationAirport="MCO";c.MaximumStops=maxStops;
        var flights=await db.Service.SearchAsync(c); Assert.Equal(count,flights.Count);
        if(count==1){var f=flights[0];Assert.Equal(1,f.Stops);Assert.Equal(new DateTimeOffset(2026,12,21,4,30,0,TimeSpan.Zero),f.ArrivalTime);}
    }

    [Fact]
    public async Task LatestPriceWinsBeforeBudgetAndPriceIdBreaksTies()
    {
        using var db = new FlightDatabase();
        db.Write("INSERT INTO FlightPrice(FlightID,CabinClass,PriceUsdCents,CapturedAt) VALUES(1,'Economy',200000,'2026-10-10 09:00:00')");
        var c=FlightDatabase.Criteria();c.Budget=1500;Assert.Empty(await db.Service.SearchAsync(c));
        c.Budget=null;var f=Assert.Single(await db.Service.SearchAsync(c));Assert.Equal(2000m,f.Price);Assert.Equal("auzigo:flight:1:economy",f.Id);
    }

    [Fact]
    public async Task NoFreshnessCutoffAndNullTagsAreNotFiltered()
    {
        using var db = new FlightDatabase();var c=FlightDatabase.Criteria();c.DepartureAirport="BNE";c.DepartureDate=new(2027,3,24);
        Assert.Equal(1340m,Assert.Single(await db.Service.SearchAsync(c)).Price);
        db.Write("INSERT INTO FlightPrice(FlightID,CabinClass,PriceUsdCents,CapturedAt) VALUES(6,'Economy',123,'2099-01-01 00:00:00')");
        Assert.Equal(1.23m,Assert.Single(await db.Service.SearchAsync(c)).Price);
    }

    [Theory]
    [InlineData("DELETE FROM FlightPrice WHERE FlightID=1 AND CabinClass='Economy'")]
    [InlineData("DELETE FROM FlightPrice WHERE FlightID=1")]
    public async Task MissingEconomyDoesNotFallback(string mutation)
    {using var db=new FlightDatabase();db.Write(mutation);Assert.Empty(await db.Service.SearchAsync(FlightDatabase.Criteria()));}

    [Theory]
    [InlineData("DELETE FROM FlightSegment WHERE FlightID=4")]
    [InlineData("UPDATE FlightSegment SET SegmentOrder=3 WHERE FlightID=4 AND SegmentOrder=2")]
    [InlineData("UPDATE FlightSegment SET DepartureAirportID=(SELECT AirportID FROM Airport WHERE IataCode='SYD') WHERE FlightID=4 AND SegmentOrder=2")]
    [InlineData("UPDATE FlightSegment SET DepartureTime='2026-11-22 21:00:00' WHERE FlightID=4 AND SegmentOrder=2")]
    [InlineData("UPDATE Flight SET FlightDate='2026-11-21' WHERE FlightID=4")]
    [InlineData("PRAGMA foreign_keys=OFF; UPDATE Flight SET AirlineID=999 WHERE FlightID=4")]
    [InlineData("PRAGMA foreign_keys=OFF; UPDATE FlightSegment SET ArrivalAirportID=999 WHERE FlightID=4")]
    [InlineData("PRAGMA ignore_check_constraints=ON; UPDATE FlightPrice SET PriceUsdCents=0 WHERE FlightID=4")]
    [InlineData("PRAGMA ignore_check_constraints=ON; UPDATE FlightSegment SET DepartureTime='bad' WHERE FlightID=4")]
    [InlineData("PRAGMA foreign_keys=OFF; INSERT INTO FlightPrice(FlightID,PriceUsdCents) VALUES(999,100)")]
    public async Task UnrelatedMalformedEconomyFailsWholeSearchBeforeFilters(string mutation)
    {
        using var db=new FlightDatabase();db.Write(mutation);
        var c=FlightDatabase.Criteria(); c.Budget=0.01m; c.PreferredAirline="Unmatched"; c.MaximumStops=0;
        await Assert.ThrowsAsync<InvalidDataException>(()=>db.Service.SearchAsync(c));
        using var retry=db.Factory.Open(); Assert.Equal(System.Data.ConnectionState.Open,retry.State);
    }

    [Fact]
    public async Task NonEconomyMalformedFlightIsNotValidatedAndEqualConnectionTimeIsAllowed()
    {
        using var db=new FlightDatabase();
        db.Write("DELETE FROM FlightPrice WHERE FlightID=4 AND CabinClass='Economy'; DELETE FROM FlightSegment WHERE FlightID=4; UPDATE FlightSegment SET DepartureTime='2026-12-20 23:15:00' WHERE FlightID=5 AND SegmentOrder=2");
        var c=FlightDatabase.Criteria();c.DestinationAirport="MCO";Assert.Single(await db.Service.SearchAsync(c));
    }

    [Fact]
    public async Task NoPartyPricingAndResultsAreIndependent()
    {
        using var db=new FlightDatabase(); var c=FlightDatabase.Criteria();c.AdultCount=10;c.ChildCount=4;
        var first=Assert.Single(await db.Service.SearchAsync(c));first.Price=-1;
        Assert.Equal(1385m,Assert.Single(await db.Service.SearchAsync(c)).Price);
    }

    [Fact]
    public async Task SortsByPriceDepartureThenOrdinalId()
    {
        using var db=new FlightDatabase();
        db.Write("""
            INSERT INTO Flight(FlightID,AirlineID,FlightNumber,FlightDate) VALUES(10,1,'X10','2026-12-20'),(20,1,'X20','2026-12-20'),(30,1,'X30','2026-12-20');
            INSERT INTO FlightSegment(FlightID,SegmentOrder,DepartureAirportID,ArrivalAirportID,DepartureTime,ArrivalTime)
            SELECT f.FlightID,1,s.DepartureAirportID,s.ArrivalAirportID,CASE WHEN f.FlightID=20 THEN '2026-12-20 04:00:00' ELSE s.DepartureTime END,s.ArrivalTime FROM Flight f CROSS JOIN FlightSegment s WHERE f.FlightID IN (10,20,30) AND s.FlightID=1;
            INSERT INTO FlightPrice(FlightID,PriceUsdCents) VALUES(10,138500),(20,138500),(30,100);
            """);
        Assert.Equal(new[]{"auzigo:flight:30:economy","auzigo:flight:20:economy","auzigo:flight:10:economy","auzigo:flight:1:economy"},(await db.Service.SearchAsync(FlightDatabase.Criteria())).Select(f=>f.Id));
    }

    [Fact]
    public async Task NullAndPreCancelledRequestsDoNotOpenConnection()
    {
        var service=new SqliteFlightService(new NeverOpen());
        await Assert.ThrowsAsync<ArgumentNullException>(()=>service.SearchAsync(null!));
        using var cts=new CancellationTokenSource();cts.Cancel();
        var error=await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>service.SearchAsync(FlightDatabase.Criteria(),cts.Token));
        Assert.Equal(cts.Token,error.CancellationToken);
    }
    [Theory]
    [InlineData(1L,"0.01")][InlineData(9999999999L,"99999999.99")]
    public async Task ExactMoneyBoundaries(long cents,string expected)
    {
        using var db=new FlightDatabase();
        db.Write($"UPDATE FlightPrice SET PriceUsdCents={cents.ToString(CultureInfo.InvariantCulture)} WHERE FlightID=1 AND CabinClass='Economy'");
        Assert.Equal(decimal.Parse(expected,CultureInfo.InvariantCulture),Assert.Single(await db.Service.SearchAsync(FlightDatabase.Criteria())).Price);
    }

    [Theory]
    [InlineData("en-US")][InlineData("tr-TR")][InlineData("fr-FR")]
    public async Task CultureDoesNotChangeMappingOrComparisons(string culture)
    {
        var previous=CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(culture);
            using var db=new FlightDatabase();var c=FlightDatabase.Criteria();c.PreferredAirline="qantas";
            var result=Assert.Single(await db.Service.SearchAsync(c));Assert.Equal(1385m,result.Price);Assert.Equal("auzigo:flight:1:economy",result.Id);
        }
        finally{CultureInfo.CurrentCulture=previous;}
    }

    [Theory]
    [InlineData("2028-02-29","00:00:00")][InlineData("2026-12-31","23:59:59")]
    public async Task ExactUtcCalendarBoundariesWithoutServerTimeConversion(string date,string time)
    {
        using var db=new FlightDatabase();
        db.Write($"UPDATE Flight SET FlightDate='{date}' WHERE FlightID=1; UPDATE FlightSegment SET DepartureTime='{date} {time}',ArrivalTime='2029-01-01 01:00:00' WHERE FlightID=1;");
        var c=FlightDatabase.Criteria();c.DepartureDate=DateOnly.ParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture);
        var f=Assert.Single(await db.Service.SearchAsync(c));Assert.Equal(TimeSpan.Zero,f.DepartureTime.Offset);Assert.Equal(c.DepartureDate,DateOnly.FromDateTime(f.DepartureTime.DateTime));
    }

    [Fact]
    public async Task RescheduleLogDoesNotChangePersistedSchedule()
    {
        using var db=new FlightDatabase();var c=FlightDatabase.Criteria();c.DestinationAirport="HNL";c.DepartureDate=new(2026,12,22);
        Assert.Equal(1190m,Assert.Single(await db.Service.SearchAsync(c)).Price);
        c.DepartureDate=new(2026,12,23);Assert.Empty(await db.Service.SearchAsync(c));
    }

    [Fact]
    public async Task UnfilteredItineraryCanHaveMoreThanFourStops()
    {
        using var db=new FlightDatabase();
        db.Write("DELETE FROM FlightSegment WHERE FlightID=1");
        // Alternate endpoints; six segments yield five stops, ending at LAX.
        for(var i=0;i<6;i++)
            db.Write($"INSERT INTO FlightSegment(FlightID,SegmentOrder,DepartureAirportID,ArrivalAirportID,DepartureTime,ArrivalTime) SELECT 1,{i+1},a.AirportID,b.AirportID,'2026-12-20 {i*2:00}:00:00','2026-12-20 {i*2+1:00}:00:00' FROM Airport a,Airport b WHERE a.IataCode='{(i%2==0?"SYD":"SFO")}' AND b.IataCode='{(i==5?"LAX":i%2==0?"SFO":"SYD")}'");
        var c=FlightDatabase.Criteria();Assert.Equal(5,Assert.Single(await db.Service.SearchAsync(c)).Stops);
        c.MaximumStops=4;Assert.Empty(await db.Service.SearchAsync(c));
    }

    [Fact]
    public async Task ConcurrentAtomicWriterCannotMixFareAndSegmentVersions()
    {
        using var db=new FlightDatabase();
        db.Write("PRAGMA journal_mode=WAL; UPDATE FlightPrice SET PriceUsdCents=10000 WHERE FlightID=1 AND CabinClass='Economy'; UPDATE FlightSegment SET ArrivalTime='2026-12-20 20:00:00' WHERE FlightID=1");
        using var ready=new ManualResetEventSlim();
        var writer=Task.Run(()=>
        {
            ready.Set();
            for(var i=0;i<30;i++)
            {
                var hour=i%2==0?21:20;var cents=i%2==0?20000:10000;
                db.Write($"BEGIN IMMEDIATE; UPDATE FlightPrice SET PriceUsdCents={cents} WHERE FlightID=1 AND CabinClass='Economy'; UPDATE FlightSegment SET ArrivalTime='2026-12-20 {hour}:00:00' WHERE FlightID=1; COMMIT;");
                Thread.Yield();
            }
        });
        try
        {
            ready.Wait();
            for(var i=0;i<30;i++)
            {
                var f=Assert.Single(await db.Service.SearchAsync(FlightDatabase.Criteria()));
                Assert.True((f.Price==100m && f.ArrivalTime.Hour==20)||(f.Price==200m && f.ArrivalTime.Hour==21));
            }
        }
        finally{await writer;}
    }

    [Fact]
    public async Task CancellationDuringExclusiveLockRemainsCancellationAndCanRetry()
    {
        using var db=new FlightDatabase();
        using var writer=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=db.Path,Pooling=false}.ToString());
        writer.Open();using var command=writer.CreateCommand();command.CommandText="BEGIN EXCLUSIVE";command.ExecuteNonQuery();
        using var cts=new CancellationTokenSource();cts.CancelAfter(100);
        var error=await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>db.Service.SearchAsync(FlightDatabase.Criteria(),cts.Token));
        Assert.Equal(cts.Token,error.CancellationToken);
        command.CommandText="ROLLBACK";command.ExecuteNonQuery();
        Assert.Single(await db.Service.SearchAsync(FlightDatabase.Criteria()));
    }

    private sealed class NeverOpen:ISqliteConnectionFactory
    {public SqliteConnection Open(CancellationToken token=default)=>throw new Exception("Must not open");}

    [Fact]
    public async Task CancellationAfterOpenDisposesAndReturnsNoPartialResults()
    {
        using var db=new FlightDatabase();using var cts=new CancellationTokenSource();
        var factory=new CancelAfterOpen(db.Factory,cts);var service=new SqliteFlightService(factory);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>service.SearchAsync(FlightDatabase.Criteria(),cts.Token));
        Assert.Equal(System.Data.ConnectionState.Closed,factory.Last!.State);
    }
    private sealed class CancelAfterOpen(ISqliteConnectionFactory inner,CancellationTokenSource source):ISqliteConnectionFactory
    {
        internal SqliteConnection? Last;
        public SqliteConnection Open(CancellationToken token=default){Last=inner.Open(token);source.Cancel();return Last;}
    }
}
