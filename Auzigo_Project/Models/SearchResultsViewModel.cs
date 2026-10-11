namespace Auzigo.Models;

public class SearchResultsViewModel
{
    public SearchCriteria Criteria { get; init; } = new();
    public IReadOnlyList<Flight> Flights { get; init; } = Array.Empty<Flight>();
    public bool IsValidSearch { get; init; }
}
