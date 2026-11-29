using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace Auzigo.Services;

public record LiveFlight(
    string DepartureAirport, string DestinationAirport, string Airline,
    DateTime DepartureTime, DateTime ArrivalTime, int Stops,
    decimal Price, string Currency, string? BookingUrl);

public class FlightApiClient
{
    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly string _key;

    public FlightApiClient(HttpClient http, IMemoryCache cache, IConfiguration config)
    {
        _http = http;
        _cache = cache;
        _key = config["FlightApi:Key"]
               ?? throw new InvalidOperationException("FlightApi:Key is not configured.");
    }

    public async Task<IReadOnlyList<LiveFlight>> SearchOneWayAsync(
        string from, string to, DateOnly date, int adults, int children,
        string cabin = "Economy", string currency = "USD", int? maxStops = null,
        CancellationToken ct = default)
    {
        from = from.ToUpperInvariant();
        to = to.ToUpperInvariant();

        var cacheKey = $"flights:{from}:{to}:{date:yyyy-MM-dd}:{adults}:{children}:{cabin}:{currency}:{maxStops}";
        if (_cache.TryGetValue(cacheKey, out IReadOnlyList<LiveFlight>? hit) && hit is not null)
            return hit;

        var url = $"onewaytrip/{_key}/{from}/{to}/{date:yyyy-MM-dd}/{adults}/{children}/0/{cabin}/{currency}?region=US";
        if (maxStops is int s) url += $"&stops={s}";

        using var res = await _http.GetAsync(url, ct);
        res.EnsureSuccessStatusCode();
        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        var flights = Parse(doc.RootElement, currency);
        _cache.Set(cacheKey, flights, TimeSpan.FromMinutes(15));
        return flights;
    }

    private static string Id(JsonElement e) =>
        e.ValueKind == JsonValueKind.String ? e.GetString() ?? "" : e.GetRawText();

    private static Dictionary<string, JsonElement> Index(JsonElement root, string prop)
    {
        var map = new Dictionary<string, JsonElement>();
        if (root.TryGetProperty(prop, out var arr) && arr.ValueKind == JsonValueKind.Array)
            foreach (var item in arr.EnumerateArray())
                if (item.TryGetProperty("id", out var id)) map[Id(id)] = item;
        return map;
    }

    private static string Str(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static IReadOnlyList<LiveFlight> Parse(JsonElement root, string currency)
    {
        var legs = Index(root, "legs");
        var places = Index(root, "places");
        var carriers = Index(root, "carriers");
        var result = new List<LiveFlight>();

        if (!root.TryGetProperty("itineraries", out var itineraries)) return result;

        foreach (var it in itineraries.EnumerateArray())
        {
            try
            {
                var legId = Id(it.GetProperty("leg_ids")[0]);
                if (!legs.TryGetValue(legId, out var leg)) continue;

                decimal? price = null;
                string? link = null;
                foreach (var opt in it.GetProperty("pricing_options").EnumerateArray())
                {
                    var amount = opt.GetProperty("price").GetProperty("amount").GetDecimal();
                    if (price is null || amount < price)
                    {
                        price = amount;
                        link = opt.TryGetProperty("items", out var items) && items.GetArrayLength() > 0
                            ? Str(items[0], "url") : null;
                    }
                }
                if (price is null) continue;

                string Code(string prop) =>
                    leg.TryGetProperty(prop, out var pid) && places.TryGetValue(Id(pid), out var p)
                        ? Str(p, "display_code") : "";

                var airline = "";
                if (leg.TryGetProperty("marketing_carrier_ids", out var cids) && cids.GetArrayLength() > 0
                    && carriers.TryGetValue(Id(cids[0]), out var c))
                    airline = Str(c, "name");

                result.Add(new LiveFlight(
                    Code("origin_place_id"), Code("destination_place_id"), airline,
                    DateTime.Parse(Str(leg, "departure")), DateTime.Parse(Str(leg, "arrival")),
                    leg.TryGetProperty("stop_count", out var sc) ? sc.GetInt32() : 0,
                    price.Value, currency, link));
            }
            catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException
                                         or FormatException or IndexOutOfRangeException)
            {
                // skip malformed itinerary
            }
        }

        return result.OrderBy(f => f.Price).ToList();
    }
}