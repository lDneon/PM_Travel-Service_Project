using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers;

public class FlightsController(IFlightService flightService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] SearchCriteria criteria, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View("SearchResults", new SearchResultsViewModel { Criteria = criteria, IsValidSearch = false });
        }

        var flights = await flightService.SearchAsync(criteria, cancellationToken);
        return View("SearchResults", new SearchResultsViewModel { Criteria = criteria, Flights = flights, IsValidSearch = true });
    }
}
