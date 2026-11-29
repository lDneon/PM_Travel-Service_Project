using Auzigo.Services;
using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers;

[ApiController]
[Route("api/airlines")]
public class AirlinesController : ControllerBase
{
    private readonly AirlineService _airlines;

    public AirlinesController(AirlineService airlines) => _airlines = airlines;

    [HttpGet]
    public IActionResult Get([FromQuery] string? q)
    {
        var results = _airlines.Search(q ?? "")
            .Select(a => new { name = a.Name, iata = a.Iata, icao = a.Icao, country = a.Country });
        return Ok(results);
    }
}