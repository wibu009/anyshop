using AnyShop.Common.Application.Outbox;

namespace AnyShop.Modules.Accounting.Application.Invoices;

/// <summary>
/// A few invoices at a time, and none for a minute after the provider did not answer. The same lanes also call carriers and
/// payment gateways and send mail, and those must not wait for a provider that is away.
/// </summary>
internal sealed class InvoiceLane(TimeProvider clock) : IOutboxGate, IDisposable
{
    private const int AtOnce = 2;
    private static readonly TimeSpan Rest = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Turn = TimeSpan.FromSeconds(1);
    private readonly SemaphoreSlim _lane = new(AtOnce);
    private DateTimeOffset _closedUntil;

    public string Kind => InvoiceWork.Issue;

    public bool IsOpen => _lane.CurrentCount > 0 && clock.GetUtcNow() >= _closedUntil;

    /// <returns>How long to wait, or null for whoever may go in. Whoever goes in has to leave.</returns>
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

    /// <summary>The provider does not answer at the moment.</summary>
    public void Close() => _closedUntil = clock.GetUtcNow() + Rest;

    /// <summary>The owner entered a new password, so nobody has to wait.</summary>
    public void Open() => _closedUntil = default;

    public void Leave() => _lane.Release();

    public void Dispose() => _lane.Dispose();
}
