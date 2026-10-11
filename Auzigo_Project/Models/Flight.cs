namespace Auzigo.Models;

// Initial search-result contract; not a database entity or a bookable offer.
public class Flight
{
    public string Id { get; set; } = string.Empty;
    public string Airline { get; set; } = string.Empty;
    public string DepartureAirport { get; set; } = string.Empty;
    public string DestinationAirport { get; set; } = string.Empty;
    public DateTimeOffset DepartureTime { get; set; }
    public DateTimeOffset ArrivalTime { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = "USD";
    public int Stops { get; set; }
}
