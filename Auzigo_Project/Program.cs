var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddScoped<Auzigo.Services.RequestUtcDate>();
// Explicit opt-in: never create, reseed or silently replace a configured database.
if (string.Equals(builder.Configuration["Flights:Provider"], "Sqlite", StringComparison.OrdinalIgnoreCase))
{
    var options = new Auzigo.Data.Sqlite.SqliteDatabaseOptions();
    builder.Configuration.GetSection("Sqlite").Bind(options);
    _ = options.ValidateAndGetPath();
    builder.Services.AddSingleton<Auzigo.Data.Sqlite.ISqliteConnectionFactory>(
        new Auzigo.Data.Sqlite.SqliteConnectionFactory(options));
    builder.Services.AddScoped<Auzigo.Services.IFlightService, Auzigo.Services.SqliteFlightService>();
}
else
{
    var provider = builder.Configuration["Flights:Provider"];
    if (!string.IsNullOrWhiteSpace(provider) && !string.Equals(provider, "Sample", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Flights:Provider must be Sample or Sqlite.");
    builder.Services.AddScoped<Auzigo.Services.IFlightService, Auzigo.Services.FlightService>();
}
builder.Services.AddScoped<Auzigo.Services.IHolidayRecommendationService, Auzigo.Services.HolidayRecommendationService>();
builder.Services.AddScoped<Auzigo.Services.IHolidayRecommendationProvider, Auzigo.Services.UnavailableHolidayRecommendationProvider>();
builder.Services.AddSingleton<Auzigo.Services.AirportService>();
builder.Services.AddSingleton<Auzigo.Services.AirlineService>();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<Auzigo.Services.FlightApiClient>(c =>
{
    c.BaseAddress = new Uri("https://api.flightapi.io/");
    c.Timeout = TimeSpan.FromSeconds(25);
}).RemoveAllLoggers(); // The provider requires the API key in the URL path.
var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

// Establish the request date before MVC binding/validation or controller execution.
app.Use(async (context, next) =>
{
    _ = context.RequestServices.GetRequiredService<Auzigo.Services.RequestUtcDate>().Today;
    await next(context);
});

app.UseAuthorization();
app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();

// Expose the entry point for in-process MVC integration tests.
public partial class Program { }
