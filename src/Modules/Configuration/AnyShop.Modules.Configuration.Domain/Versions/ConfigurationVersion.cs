using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Configuration.Domain.Versions;

/// <summary>A published configuration. Never edited. The highest number is in use.</summary>
public sealed class ConfigurationVersion
{
    private ConfigurationVersion()
    {
    }

    public int Number { get; private set; }
    public ConfigurationSnapshot Snapshot { get; private set; } = null!;
    public VersionSource Source { get; private set; }
    public Guid? DraftId { get; private set; }

    /// <summary>The earlier version this one brought back.</summary>
    public int? RestoredVersion { get; private set; }
    public DateTimeOffset PublishedAt { get; private set; }
    public Actor PublishedBy { get; private set; } = null!;

    public static ConfigurationVersion Initial(ConfigurationSnapshot snapshot, DateTimeOffset now) =>
        new() { Number = 1, Snapshot = snapshot, Source = VersionSource.Initial, PublishedBy = Actor.System, PublishedAt = now };

    public ConfigurationVersion Next(ConfigurationSnapshot snapshot, Guid draftId, Actor actor, DateTimeOffset now) =>
        new()
        {
            Number = Number + 1, Snapshot = snapshot, Source = VersionSource.Draft, DraftId = draftId, PublishedBy = actor, PublishedAt = now,
        };

    /// <summary>Rolling back publishes an earlier version again; the versions in between stay in the history.</summary>
    /// <param name="expectedCurrent">The version the person saw as current, so repeating the request does nothing new.</param>
    public Result<ConfigurationVersion> RollBackTo(ConfigurationVersion earlier, int expectedCurrent, Actor actor, DateTimeOffset now) =>
        !actor.IsHuman ? ConfigurationErrors.PeopleOnly
        : Number != expectedCurrent ? ConfigurationErrors.VersionChanged
        : Snapshot.DifferencesTo(earlier.Snapshot).Count == 0 ? ConfigurationErrors.NothingToRollBack
        : new ConfigurationVersion
        {
            Number = Number + 1, Snapshot = earlier.Snapshot, Source = VersionSource.RollBack, RestoredVersion = earlier.Number,
            PublishedBy = actor, PublishedAt = now,
        };
}
