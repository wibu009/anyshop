namespace AnyShop.Modules.Orders.Application.Online.Messages;

/// <summary>
/// One message at a time, and none for a minute after the mail server did not answer. The same workers also call carriers
/// and payment gateways, and those must not wait for a mail server that is away.
/// </summary>
internal sealed class MailLane(TimeProvider clock) : IDisposable
{
    public static readonly TimeSpan Rest = TimeSpan.FromMinutes(1);
    private readonly SemaphoreSlim _lane = new(1);
    private DateTimeOffset _closedUntil;

    /// <returns>False if somebody else is sending, or the mail server rests. Whoever enters has to leave.</returns>
    public bool TryEnter()
    {
        if (!_lane.Wait(0))
        {
            return false;
        }

        if (clock.GetUtcNow() >= _closedUntil)
        {
            return true;
        }

        _lane.Release();
        return false;
    }

    public void Leave(bool hasAnswered)
    {
        _closedUntil = hasAnswered ? default : clock.GetUtcNow() + Rest;
        _lane.Release();
    }

    public void Dispose() => _lane.Dispose();
}
