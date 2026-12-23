namespace AnyShop.IntegrationTests.Abstractions;

/// <summary>The real time, plus what a test skips.</summary>
public sealed class TestClock : TimeProvider
{
    private TimeSpan _skipped;

    public void Skip(TimeSpan time) => _skipped += time;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _skipped;
}
