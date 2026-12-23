using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Configuration.Domain.Drafts;

/// <summary>
/// Changes that are not in use yet. Every edit makes a new revision, and an approval counts for one exact
/// revision (rule 9.3).
/// </summary>
public sealed class Draft
{
    private Draft()
    {
    }

    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public DraftStatus Status { get; private set; }

    /// <summary>The published version the changes were made for.</summary>
    public int BaseVersion { get; private set; }
    public int Revision { get; private set; }
    public IReadOnlyList<ConfigurationChange> Changes { get; private set; } = [];

    /// <summary>Empty unless the current revision is approved.</summary>
    public DateTimeOffset? ApprovedAt { get; private set; }
    public Guid? ApprovedById { get; private set; }

    public Actor CreatedBy { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Who wrote the revision that is on the screen. It can be an AI, even if a person made the draft.</summary>
    public Actor UpdatedBy { get; private set; } = null!;
    public DateTimeOffset UpdatedAt { get; private set; }

    public static Draft Create(
        string title, IReadOnlyList<ConfigurationChange> changes, int currentVersion, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), Title = title, Status = DraftStatus.Open, BaseVersion = currentVersion, Revision = 1,
            Changes = changes, CreatedBy = actor, CreatedAt = now, UpdatedBy = actor, UpdatedAt = now,
        };

    /// <summary>Replaces the changes. An earlier approval no longer counts.</summary>
    public Result Edit(int revision, string title, IReadOnlyList<ConfigurationChange> changes, Actor actor, DateTimeOffset now)
    {
        var allowed = CheckOpen(revision);
        if (allowed.IsSuccess)
        {
            (Title, Changes) = (title, changes);
            StartRevision(actor, now);
        }

        return allowed;
    }

    /// <summary>
    /// Puts the same changes on top of the version that is published now. The result can differ from what was
    /// checked before, so it needs a new approval (rule 9.4).
    /// </summary>
    public Result MoveToVersion(int revision, int currentVersion, Actor actor, DateTimeOffset now)
    {
        var allowed = CheckOpen(revision);
        if (allowed.IsSuccess && BaseVersion != currentVersion)
        {
            BaseVersion = currentVersion;
            StartRevision(actor, now);
        }

        return allowed;
    }

    /// <param name="revision">The revision the person looked at.</param>
    public Result Approve(int revision, int currentVersion, Actor actor, DateTimeOffset now)
    {
        var allowed = CheckDecision(revision, currentVersion, actor);
        if (allowed.IsSuccess)
        {
            (ApprovedAt, ApprovedById) = (now, actor.Id);
        }

        return allowed;
    }

    public Result Publish(int revision, int currentVersion, Actor actor, DateTimeOffset now)
    {
        var allowed = CheckDecision(revision, currentVersion, actor);
        if (!allowed.IsSuccess)
        {
            return allowed;
        }

        if (ApprovedAt is null)
        {
            return ConfigurationErrors.NotApproved;
        }

        (Status, UpdatedAt) = (DraftStatus.Published, now);
        return Result.Success;
    }

    public Result Discard(int revision, DateTimeOffset now)
    {
        var allowed = CheckOpen(revision);
        if (allowed.IsSuccess)
        {
            (Status, UpdatedAt) = (DraftStatus.Discarded, now);
        }

        return allowed;
    }

    private Result CheckDecision(int revision, int currentVersion, Actor actor) =>
        !actor.IsHuman ? ConfigurationErrors.PeopleOnly
        : CheckOpen(revision) is { IsSuccess: false } refused ? refused
        : BaseVersion != currentVersion ? ConfigurationErrors.Outdated
        : Result.Success;

    private Result CheckOpen(int revision) =>
        Status != DraftStatus.Open ? ConfigurationErrors.Closed(Status)
        : Revision != revision ? ConfigurationErrors.Edited
        : Result.Success;

    private void StartRevision(Actor actor, DateTimeOffset now)
    {
        Revision++;
        (ApprovedAt, ApprovedById) = (null, null);
        (UpdatedBy, UpdatedAt) = (actor, now);
    }
}
