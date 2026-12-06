
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers;

public class FlightsApiController(
    IFlightService FlightService,
    FlightApiClient flightApi) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] SearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        // Validate submitted search criteria
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;

            return View("~/Views/Flights/SearchResults.cshtml",
                new SearchResultsViewModel
                {
                    Criteria = criteria,
                    IsValidSearch = false
                });
        }
        /*
        // Roundtrip is not supported by the one-way API method yet
        if (criteria.TripType == TripType.Roundtrip)
        {
            var vm = new SearchResultsViewModel
            {
                Criteria = criteria,
                IsValidSearch = true,
                LiveError = "Roundtrip live search is coming soon. Please search one-way flights."
            };

            return View("~/Views/Flights/SearchResults.cshtml", vm);
        }*/

        // Create results view model
        var results = new SearchResultsViewModel
        {
            Criteria = criteria,
            IsValidSearch = true
        };

        // Search FlightAPI for live flights
        try
        {/*
            var live = await flightApi.SearchOneWayAsync(
                criteria.DepartureAirport,
                criteria.DestinationAirport,
                criteria.DepartureDate!.Value,
                criteria.AdultCount,
                criteria.ChildCount,
                maxStops: criteria.MaximumStops,
                ct: cancellationToken
            );*/
            var returnDate = criteria.TripType == TripType.Roundtrip
                ? criteria.ReturnDate
                : null;

            var live = await flightApi.SearchAsync(
                criteria.DepartureAirport,
                criteria.DestinationAirport,
                criteria.DepartureDate!.Value,
                returnDate,
                criteria.AdultCount,
                criteria.ChildCount,
                maxStops: criteria.MaximumStops,
                ct: cancellationToken
            );

            // Apply preferred airline filter
            if (!string.IsNullOrWhiteSpace(criteria.PreferredAirline))
            {
                live = live.Where(f =>
                    f.Airline.Contains(
                        criteria.PreferredAirline,
                        StringComparison.OrdinalIgnoreCase
                    )).ToList();
            }

            // Apply budget filter
            if (criteria.Budget is decimal budget)
            {
                live = live.Where(f => f.Price <= budget).ToList();
            }

            results.LiveFlights = live;
        }
        catch (HttpRequestException)
        {
            results.LiveError =
                "Unable to retrieve live flights. Please try again later.";
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            results.LiveError =
                "The flight search timed out. Please try again.";
        }

        return View("~/Views/Flights/SearchResults.cshtml", results);
    }
}
