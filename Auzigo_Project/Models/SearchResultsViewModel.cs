namespace Auzigo.Models;

public class SearchResultsViewModel
{
    public SearchCriteria Criteria { get; init; } = new();
    public IReadOnlyList<Flight> Flights { get; init; } = Array.Empty<Flight>();
    public bool IsValidSearch { get; init; }
    public IReadOnlyList<Auzigo.Services.LiveFlight> LiveFlights { get; set; } = Array.Empty<Auzigo.Services.LiveFlight>();
    public string? LiveError { get; set; }
    public bool IsLiveSearch { get; init; }
}
