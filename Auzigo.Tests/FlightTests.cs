using Auzigo.Controllers;
using Auzigo.Models;
using Auzigo.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Tests;

public class FlightTests
{
    private sealed class RecordingService : IFlightService
    {
        public SearchCriteria? Criteria;
        public CancellationToken Token;
        public IReadOnlyList<Flight> Results = [new Flight { Id = "test-only" }];
        public Task<IReadOnlyList<Flight>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default)
        {
            Criteria = criteria;
            Token = cancellationToken;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Results);
        }
    }

    [Fact]
    public async Task ValidSearchPreservesCriteriaResultsAndToken()
    {
        var service = new RecordingService();
        var controller = new FlightsController(service);
        var criteria = SearchCriteriaTests.Valid();
        using var cancellation = new CancellationTokenSource();
        var view = Assert.IsType<ViewResult>(await controller.Search(criteria, cancellation.Token));
        var model = Assert.IsType<SearchResultsViewModel>(view.Model);
        Assert.Equal("SearchResults", view.ViewName);
        Assert.True(model.IsValidSearch);
        Assert.Same(criteria, model.Criteria);
        Assert.Same(service.Results, model.Flights);
        Assert.Same(criteria, service.Criteria);
        Assert.Equal(cancellation.Token, service.Token);
    }

    [Fact]
    public async Task InvalidSearchReturns400AndDoesNotCallService()
    {
        var service = new RecordingService();
        var controller = new FlightsController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        controller.ModelState.AddModelError("DepartureDate", "Invalid date");
        var criteria = SearchCriteriaTests.Valid();
        var view = Assert.IsType<ViewResult>(await controller.Search(criteria, default));
        var model = Assert.IsType<SearchResultsViewModel>(view.Model);
        Assert.Equal(400, controller.Response.StatusCode);
        Assert.False(model.IsValidSearch);
        Assert.Same(criteria, model.Criteria);
        Assert.Null(service.Criteria);
        Assert.False(view.ViewData.ModelState.IsValid);
    }

    [Fact]
    public async Task ControllerPropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var service = new RecordingService();
        var controller = new FlightsController(service);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => controller.Search(SearchCriteriaTests.Valid(), cancellation.Token));
        Assert.Equal(cancellation.Token, service.Token);
    }

    [Fact]
    public async Task UnmatchedSampleDateReturnsEmptyAndRejectsNullAndCancellation()
    {
        var service = new FlightService(new RequestUtcDate(new FixedClock()));
        var unmatched = SearchCriteriaTests.Valid();
        unmatched.DepartureDate = unmatched.DepartureDate!.Value.AddDays(2);
        Assert.Empty(await service.SearchAsync(unmatched));
        await Assert.ThrowsAsync<ArgumentNullException>(() => service.SearchAsync(null!));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.SearchAsync(SearchCriteriaTests.Valid(), cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
    }
}
