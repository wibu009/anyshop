namespace AnyShop.IntegrationTests.Abstractions;

/// <summary>The real time, plus what a test skips.</summary>
public sealed class TestClock : TimeProvider
{
    private TimeSpan _skipped;

    public void Skip(TimeSpan time) => _skipped += time;

    /// <summary>Goes to where the next period begins, so all of it is left.</summary>
    public void SkipToNext(TimeSpan period) => Skip(TimeSpan.FromTicks(period.Ticks - (GetUtcNow().UtcTicks % period.Ticks)));

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _skipped;
}
