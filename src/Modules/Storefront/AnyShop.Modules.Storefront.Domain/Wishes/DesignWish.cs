using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Domain.Wishes;

/// <summary>What a person asks the AI to change in a draft, in their own words.</summary>
public sealed class DesignWish
{
    /// <summary>After this time without a sign of life, another worker may take the wish.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(10);

    /// <summary>A person who sets up an AI because of a wish still gets it.</summary>
    public static readonly TimeSpan Freshness = TimeSpan.FromHours(1);

    /// <summary>Enough to say what changed, and too short to deliver a program or an essay.</summary>
    public const int LongestAnswer = 600;

    private const int MostTakes = 6;
    private const int MostRuns = 3;
    private const string NeverFinished = "The AI began several times and never finished. Try a smaller wish.";

    private DesignWish()
    {
    }

    /// <summary>Made by the browser, so asking again after a lost answer is not a second wish.</summary>
    public Guid Id { get; private set; }
    public Guid DraftId { get; private set; }
    public string Text { get; private set; } = null!;

    public const string StartPage = "home";
    private const string EventPrefix = "event:";

    /// <summary>The page that was on the screen: its key, or <c>event:</c> and a key for the start page of an event.</summary>
    public string Page { get; private set; } = null!;
    public string? EventKey => Page.StartsWith(EventPrefix, StringComparison.Ordinal) ? Page[EventPrefix.Length..] : null;
    public WishStatus Status { get; private set; }

    /// <summary>What the AI says at the end.</summary>
    public string? Answer { get; private set; }
    /// <summary>The AI employee that the person chose, or that took it. Null while anybody may take it.</summary>
    public Guid? DesignerId { get; private set; }
    public Guid? WorkerId { get; private set; }

    /// <summary>How often a worker asked for it. A script and the AI that it starts both ask.</summary>
    public int Takes { get; private set; }
    /// <summary>Which run of the designer in the server has it.</summary>
    public Guid? RunId { get; private set; }
    public int Runs { get; private set; }

    /// <summary>When the designer in the server first began with it. This is what its limit for a day counts.</summary>
    public DateTimeOffset? BuiltInAt { get; private set; }

    /// <summary>When it last changed or was worked on.</summary>
    public DateTimeOffset MovedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsOpen => Status is WishStatus.Waiting or WishStatus.Working;

    public static DesignWish Create(Guid id, Guid draftId, string text, string page, Guid? designerId, Actor actor, DateTimeOffset now) =>
        new() { DesignerId = designerId, Id = id, DraftId = draftId, Text = text, Page = page, Status = WishStatus.Waiting, Actor = actor, CreatedAt = now, MovedAt = now };

    /// <returns>False if workers began with it again and again and never finished. Every try costs somebody money.</returns>
    public bool TryTake(Guid workerId, DateTimeOffset now)
    {
        if (Takes >= MostTakes)
        {
            (Status, Answer, MovedAt) = (WishStatus.Cancelled, NeverFinished, now);
            return false;
        }

        (Status, DesignerId, WorkerId, RunId, Takes, MovedAt) = (WishStatus.Working, null, workerId, null, Takes + 1, now);
        return true;
    }

    /// <summary>The worker is still at it.</summary>
    public Result Continue(Guid workerId, DateTimeOffset now)
    {
        if (Status != WishStatus.Working || WorkerId != workerId)
        {
            return WishErrors.NotYours;
        }

        MovedAt = now;
        return Result.Success;
    }

    public Result Finish(Guid workerId, string answer, DateTimeOffset now)
    {
        var allowed = Continue(workerId, now);
        if (allowed.IsSuccess)
        {
            (Status, Answer) = (WishStatus.Done, answer);
        }

        return allowed;
    }

    /// <summary>The wish is not about the web shop, so the AI says no before it costs more.</summary>
    public Result Decline(Guid workerId, string reason, DateTimeOffset now)
    {
        var allowed = Continue(workerId, now);
        if (allowed.IsSuccess)
        {
            (Status, Answer) = (WishStatus.Declined, reason);
        }

        return allowed;
    }

    /// <summary>The designer in the server begins. Every run has an ID of its own, because all servers of a shop are the same worker.</summary>
    /// <returns>False if somebody works on it, or if it was tried often enough.</returns>
    public bool TryRun(Guid designerId, Guid workerId, Guid runId, DateTimeOffset now)
    {
        if (Status == WishStatus.Working && now - MovedAt <= Patience)
        {
            return false;
        }

        if (Runs >= MostRuns)
        {
            GiveUp(NeverFinished, now);
            return false;
        }

        // It counts for the day on which it began, so a wish that was interrupted can go on.
        (Status, DesignerId, WorkerId, RunId, Runs, BuiltInAt, MovedAt) = (WishStatus.Working, designerId, workerId, runId, Runs + 1, BuiltInAt ?? now, now);
        return true;
    }

    /// <summary>The run ended without an answer. It says so only if nobody else has the wish by now.</summary>
    /// <param name="why">For the person who wished. Null if the server stops, so another run goes on later.</param>
    public void EndRun(Guid runId, string? why, DateTimeOffset now)
    {
        if (Status != WishStatus.Working || RunId != runId)
        {
            return;
        }

        if (why is null)
        {
            (Status, WorkerId, RunId, MovedAt) = (WishStatus.Waiting, null, null, now);
        }
        else
        {
            GiveUp(why, now);
        }
    }

    /// <param name="why">For the person who wished.</param>
    public void GiveUp(string why, DateTimeOffset now)
    {
        if (IsOpen)
        {
            (Status, Answer, MovedAt) = (WishStatus.Cancelled, why, now);
        }
    }

    public void Cancel(DateTimeOffset now)
    {
        if (IsOpen)
        {
            (Status, MovedAt) = (WishStatus.Cancelled, now);
        }
    }
}

public enum WishStatus
{
    Waiting,
    Working,
    Done,
    Cancelled,

    /// <summary>It had nothing to do with the web shop.</summary>
    Declined,
}
