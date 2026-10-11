using Auzigo.Models;

namespace Auzigo.Services;

public interface IFlightService
{
    Task<IReadOnlyList<Flight>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default);
}
