namespace Auzigo.Services;

/// <summary>
/// One UTC calendar date per DI scope (one HTTP request in MVC).
/// Middleware captures it before model validation; all consumers reuse that value.
/// Lazy capture also permits standalone service tests without reading a cancelled
/// request's clock. No state is shared between requests.
/// </summary>
public sealed class RequestUtcDate(TimeProvider clock)
{
    private readonly Lazy<DateOnly> today = new(() =>
        DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));

    public DateOnly Today => today.Value;
}
