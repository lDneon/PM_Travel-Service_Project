using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers;

[ApiController]
[Route("api/holiday-recommendations")]
public sealed class HolidayRecommendationsController(
    IHolidayRecommendationService service,
    ILogger<HolidayRecommendationsController> logger) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<HolidayRecommendationResponse>> Get(
        [FromQuery] HolidayRecommendationRequest request, CancellationToken cancellationToken)
    {
        // ApiController returns validation ProblemDetails (400) before this action.
        if (request.TripType == TripType.Roundtrip)
            return Problem(statusCode: StatusCodes.Status501NotImplemented,
                title: "Round-trip search is not implemented",
                detail: "Round-trip itinerary execution is not yet available. No recommendations have been searched.");

        try
        {
            return Ok(await service.RecommendAsync(request, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // Client cancellation must never become a successful empty response.
        }
        catch (HolidayRecommendationsUnavailableException)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Holiday recommendations are unavailable",
                detail: "The holiday recommendation data provider is not configured yet.");
        }
        catch (OperationCanceledException)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Holiday recommendation search timed out");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Holiday recommendation provider failed.");
            return Problem(statusCode: StatusCodes.Status500InternalServerError,
                title: "Holiday recommendation search failed",
                detail: "Recommendations could not be retrieved. Please try again later.");
        }
    }
}
