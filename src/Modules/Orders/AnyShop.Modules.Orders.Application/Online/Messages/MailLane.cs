namespace AnyShop.Modules.Orders.Application.Online.Messages;

/// <summary>
/// One message at a time, and none for a minute after the mail server did not answer. The same workers also call carriers
/// and payment gateways, and those must not wait for a mail server that is away.
/// </summary>
internal sealed class MailLane(TimeProvider clock) : IDisposable
{
    public static readonly TimeSpan Rest = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Turn = TimeSpan.FromSeconds(3);
    private readonly SemaphoreSlim _lane = new(1);
    private DateTimeOffset _closedUntil;

    /// <returns>How long to wait, if somebody else is sending or the mail server rests. Whoever enters has to leave.</returns>
    public TimeSpan? TryEnter()
    {
        if (!_lane.Wait(0))
        {
            return Turn;
        }

        var rest = _closedUntil - clock.GetUtcNow();
        if (rest <= TimeSpan.Zero)
        {
            return null;
        }

        _lane.Release();
        return rest;
    }

    /// <param name="isAway">No message goes out at the moment.</param>
    public void Leave(bool isAway)
    {
        _closedUntil = isAway ? clock.GetUtcNow() + Rest : default;
        _lane.Release();
    }

    public void Dispose() => _lane.Dispose();
}
