using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Auzigo.Services;

public record Airport(string Name, string City, string Country, string Iata);

public class AirportService
{
    private readonly List<Airport> _airports = new();

    public AirportService(IWebHostEnvironment env)
    {
        var path = Path.Combine(env.ContentRootPath, "Data", "airports.dat");
        using var parser = new TextFieldParser(path, Encoding.UTF8)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true
        };
        parser.SetDelimiters(",");

        // Columns: 0 id, 1 name, 2 city, 3 country, 4 IATA, 5 ICAO, ... 12 type
        while (!parser.EndOfData)
        {
            var f = parser.ReadFields();
            if (f is null || f.Length < 13) continue;
            if (f[4].Length != 3 || f[12] != "airport") continue; // skips "\N" and stations/ports
            _airports.Add(new Airport(f[1], f[2], f[3], f[4].ToUpperInvariant()));
        }
    }

    public IEnumerable<Airport> Search(string query, string? country, int max = 8)
    {
        query = query.Trim();
        if (query.Length < 2) return Enumerable.Empty<Airport>();

        var pool = string.IsNullOrWhiteSpace(country)
            ? _airports
            : _airports.Where(a => a.Country.Equals(country, StringComparison.OrdinalIgnoreCase));

        const StringComparison ic = StringComparison.OrdinalIgnoreCase;
        return pool
            .Select(a => new
            {
                Airport = a,
                Rank = a.Iata.Equals(query, ic) ? 0
                     : a.Iata.StartsWith(query, ic) ? 1
                     : a.City.StartsWith(query, ic) ? 2
                     : a.Name.Contains(query, ic) || a.City.Contains(query, ic) ? 3
                     : 99
            })
            .Where(x => x.Rank < 99)
            .OrderBy(x => x.Rank).ThenBy(x => x.Airport.City)
            .Take(max)
            .Select(x => x.Airport);
    }
}