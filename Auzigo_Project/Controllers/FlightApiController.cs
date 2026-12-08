using System.Text.Json;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers;

public class FlightsApiController(FlightApiClient flightApi) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] SearchCriteria criteria, CancellationToken cancellationToken)
    {
        var results = new SearchResultsViewModel
        {
            Criteria = criteria, IsValidSearch = ModelState.IsValid, IsLiveSearch = true
        };
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View("~/Views/Flights/SearchResults.cshtml", results);
        }
        try
        {
            var flights = await flightApi.SearchAsync(criteria.DepartureAirport, criteria.DestinationAirport,
                criteria.DepartureDate!.Value, criteria.TripType == TripType.Roundtrip ? criteria.ReturnDate : null,
                criteria.AdultCount, criteria.ChildCount, maxStops: criteria.MaximumStops, ct: cancellationToken);
            if (!string.IsNullOrWhiteSpace(criteria.PreferredAirline))
                flights = flights.Where(f => f.Airline.Contains(criteria.PreferredAirline, StringComparison.OrdinalIgnoreCase)).ToList();
            if (criteria.Budget is decimal budget)
                flights = flights.Where(f => f.Price <= budget).ToList();
            results.LiveFlights = flights;
        }
        catch (HttpRequestException)
        {
            results.LiveError = "Live fares are temporarily unavailable. Try again later, or explore our sample flights.";
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            results.LiveError = "The flight search timed out. Please try again, or explore our sample flights.";
        }
        catch (JsonException)
        {
            results.LiveError = "The flight provider returned an unreadable response. Please try again later.";
        }
        catch (InvalidOperationException)
        {
            results.LiveError = "The flight provider returned an unexpected response. Please try again later.";
        }
        return View("~/Views/Flights/SearchResults.cshtml", results);
    }
}
