using AnyShop.Common.Application.Outbox;

namespace AnyShop.Modules.Orders.Application.Online.Messages;

/// <summary>
/// A few messages at a time, and none for a minute after the mail server did not answer. The same lanes also call carriers
/// and payment gateways, and those must not wait for a mail server that is away.
/// </summary>
internal sealed class MailLane(TimeProvider clock) : IOutboxGate, IDisposable
{
    /// <summary>Mail providers do not like more connections of one sender either.</summary>
    private const int AtOnce = 3;
    private static readonly TimeSpan Rest = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Turn = TimeSpan.FromSeconds(1);
    private readonly SemaphoreSlim _lane = new(AtOnce);
    private DateTimeOffset _closedUntil;

    public string Kind => CustomerMail.Work;

    public bool IsOpen => _lane.CurrentCount > 0 && clock.GetUtcNow() >= _closedUntil;

    /// <returns>How long to wait, if too many are sending or the mail server rests. Whoever enters has to leave.</returns>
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
        if (isAway)
        {
            _closedUntil = clock.GetUtcNow() + Rest;
        }

        _lane.Release();
    }

    public void Dispose() => _lane.Dispose();
}
