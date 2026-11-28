using Auzigo.Services;
using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers;

[ApiController]
[Route("api/airports")]
public class AirportsController : ControllerBase
{
    private readonly AirportService _airports;

    public AirportsController(AirportService airports) => _airports = airports;

    [HttpGet]
    public IActionResult Get([FromQuery] string? q, [FromQuery] string? country)
    {
        var results = _airports.Search(q ?? "", country)
            .Select(a => new { iata = a.Iata, name = a.Name, city = a.City, country = a.Country });
        return Ok(results);
    }
}