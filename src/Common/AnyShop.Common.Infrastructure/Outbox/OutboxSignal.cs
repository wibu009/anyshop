namespace AnyShop.Common.Infrastructure.Outbox;

/// <param name="Lanes">How many pieces of work this server does at the same time. Most of the time, they wait for somebody outside.</param>
/// <param name="Pause">How often a lane without work looks for work that is due now, or that another server saved.</param>
public sealed record OutboxOptions(int Lanes, TimeSpan Pause)
{
    /// <summary>With fewer, slow mail servers could keep refunds waiting.</summary>
    public const int FewestLanes = 4;

    public static OutboxOptions Default { get; } = new(Lanes: 8, TimeSpan.FromSeconds(3));
}

/// <summary>Tells the lanes of this server that there is new work, so nobody waits for the next look.</summary>
public sealed class OutboxSignal(OutboxOptions options) : IDisposable
{
    private readonly SemaphoreSlim _news = new(0);

    /// <summary>Only after the work was committed, or a lane would look too early.</summary>
    /// <param name="count">How many pieces of work there are.</param>
    public void Ring(int count)
    {
        // More than one call for each lane helps nobody: a lane goes on until there is nothing left.
        if (Math.Min(count, options.Lanes - _news.CurrentCount) is > 0 and var missing)
        {
            _news.Release(missing);
        }
    }

    public Task WaitAsync(CancellationToken ct) => _news.WaitAsync(options.Pause, ct);

    public void Dispose() => _news.Dispose();
}

/// <summary>How much work the current request added or woke up.</summary>
internal sealed class OutboxNews
{
    public int Count { get; set; }
}
