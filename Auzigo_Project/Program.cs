var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddScoped<Auzigo.Services.RequestUtcDate>();
builder.Services.AddScoped<Auzigo.Services.IFlightService, Auzigo.Services.FlightService>();
builder.Services.AddScoped<Auzigo.Services.IHolidayRecommendationService, Auzigo.Services.HolidayRecommendationService>();
builder.Services.AddScoped<Auzigo.Services.IHolidayRecommendationProvider, Auzigo.Services.UnavailableHolidayRecommendationProvider>();
builder.Services.AddSingleton<Auzigo.Services.AirportService>();
builder.Services.AddSingleton<Auzigo.Services.AirlineService>();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<Auzigo.Services.FlightApiClient>(c =>
                                                                c.BaseAddress = new Uri("https://api.flightapi.io/"));

// Login: cookie authentication plus the user store in Services/UserStore.cs.
builder.Services.AddSingleton<Auzigo.Services.UserStore>();
builder.Services.AddAuthentication(Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
               {
                   options.LoginPath = "/Account/Login";
                   options.AccessDeniedPath = "/Account/Login";
                   options.ExpireTimeSpan = TimeSpan.FromHours(8);
                   options.SlidingExpiration = true;
                   options.Cookie.Name = "Auzigo.Auth";
                   options.Cookie.HttpOnly = true;
                   options.Cookie.SameSite = SameSiteMode.Lax;
               });

// Optional: read flights from the project's SQLite database instead of the sample provider.
// Only active when Sqlite:DatabasePath is set (absolute path to a database built with
// database/sqlite/foundation.py). Leave it unset to keep the current behaviour.
var sqlitePath = builder.Configuration["Sqlite:DatabasePath"];
if (!string.IsNullOrWhiteSpace(sqlitePath))
{
    builder.Services.AddSingleton(new Auzigo.Data.Sqlite.SqliteDatabaseOptions
                                  {
                                      DatabasePath = sqlitePath,
                                      CommandTimeoutSeconds = builder.Configuration.GetValue<int>("Sqlite:CommandTimeoutSeconds", 5)
                                      });
    builder.Services.AddSingleton<Auzigo.Data.Sqlite.ISqliteConnectionFactory, Auzigo.Data.Sqlite.SqliteConnectionFactory>();
    builder.Services.AddScoped<Auzigo.Services.IFlightService, Auzigo.Services.SqliteFlightService>();
}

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

app.UseAuthentication();
app.UseAuthorization();
//Flight test endpoint

app.MapGet("/api/flight-test", async (Auzigo.Services.FlightApiClient api) =>
           await api.SearchAsync("SYD", "LAX", new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 29), 2, 1));

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// Expose the entry point for in-process MVC integration tests.
public partial class Program { }
