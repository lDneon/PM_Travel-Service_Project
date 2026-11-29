using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Auzigo.Services;

public record Airline(string Name, string Iata, string Icao, string Country);

public class AirlineService
{
    private readonly List<Airline> _airlines = new();

    public AirlineService(IWebHostEnvironment env)
    {
        var path = Path.Combine(env.ContentRootPath, "Data", "airlines.dat");
        using var parser = new TextFieldParser(path, Encoding.UTF8)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true
        };
        parser.SetDelimiters(",");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Columns: 0 id, 1 name, 2 alias, 3 IATA, 4 ICAO, 5 callsign, 6 country, 7 active
        while (!parser.EndOfData)
        {
            string[]? f;
            try { f = parser.ReadFields(); }
            catch (MalformedLineException) { continue; }

            if (f is null || f.Length < 8) continue;
            if (!f[^1].Equals("Y", StringComparison.OrdinalIgnoreCase)) continue; // active only

            var name = f[1].Trim();
            var iata = f[3].Trim();
            var icao = f[4].Trim();
            if (name.Length == 0 || name is "Unknown" or "Private flight") continue;

            if (iata.Length != 2) iata = "";
            if (icao.Length != 3) icao = "";
            if (iata == "" && icao == "") continue;

            // rows with extra commas have shifted columns, so only trust country on clean rows
            var country = f.Length == 8 ? f[6].Trim() : "";

            if (!seen.Add($"{name}|{iata}")) continue;
            _airlines.Add(new Airline(name, iata, icao, country));
        }
    }

    public IEnumerable<Airline> Search(string query, int max = 8)
    {
        query = query.Trim();
        if (query.Length < 2) return Enumerable.Empty<Airline>();

        const StringComparison ic = StringComparison.OrdinalIgnoreCase;
        return _airlines
            .Select(a => new
            {
                Airline = a,
                Rank = a.Iata.Equals(query, ic) || a.Icao.Equals(query, ic) ? 0
                     : a.Name.StartsWith(query, ic) ? 1
                     : a.Name.Contains(query, ic) ? 2
                     : 99
            })
            .Where(x => x.Rank < 99)
            .OrderBy(x => x.Rank).ThenBy(x => x.Airline.Name)
            .Take(max)
            .Select(x => x.Airline);
    }
}