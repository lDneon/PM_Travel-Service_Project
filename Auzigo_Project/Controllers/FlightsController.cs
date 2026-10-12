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

        // Valid input is distinct from supported execution. Never return outbound
        // samples as a complete roundtrip itinerary or call the one-way service.
        if (criteria.TripType == TripType.Roundtrip)
        {
            return Problem(
                statusCode: StatusCodes.Status501NotImplemented,
                title: "Round-trip search is not implemented",
                detail: "Round-trip itinerary execution is not yet available. No outbound or return flights have been searched.");
        }

        var flights = await flightService.SearchAsync(criteria, cancellationToken);
        return View("SearchResults", new SearchResultsViewModel { Criteria = criteria, Flights = flights, IsValidSearch = true });
    }
}
