using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Domain.Wishes;

/// <summary>What a person asks the AI to change in a draft, in their own words.</summary>
public sealed class DesignWish
{
    /// <summary>After this time without a sign of life, another worker may take the wish.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(10);

    /// <summary>After this time nobody expects any more that a waiting wish happens, and costs money. Longer than a day, because a limit for a day can hold it up.</summary>
    public static readonly TimeSpan Freshness = TimeSpan.FromDays(2);

    /// <summary>Enough to say what changed, and too short to deliver a program or an essay.</summary>
    public const int LongestAnswer = 600;

    /// <summary>All text that an AI may write into a draft for one wish. Enough for several pages of a shop.</summary>
    public const int MostText = 30_000;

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

    /// <summary>The AI that the person asked for. Others do it only if this one cannot. Null if anybody may do it.</summary>
    public Guid? ChosenId { get; private set; }

    /// <summary>The AI in the server that last worked on it.</summary>
    public Guid? DesignerId { get; private set; }

    /// <summary>The name of whoever works on it or did it. It stays in the history when the AI is gone.</summary>
    public string? DoneBy { get; private set; }

    /// <summary>What the provider counted, or a guess if it does not count. Only for an AI in the server.</summary>
    public long Tokens { get; private set; }

    /// <summary>How much text it brought into the draft so far.</summary>
    public int Written { get; private set; }
    public Guid? WorkerId { get; private set; }

    /// <summary>How often a worker asked for it. A script and the AI that it starts both ask.</summary>
    public int Takes { get; private set; }
    /// <summary>Which run of the designer in the server has it.</summary>
    public Guid? RunId { get; private set; }
    public int Runs { get; private set; }

    /// <summary>When it last changed or was worked on.</summary>
    public DateTimeOffset MovedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsOpen => Status is WishStatus.Waiting or WishStatus.Working;

    public static DesignWish Create(Guid id, Guid draftId, string text, string page, Guid? chosenId, Actor actor, DateTimeOffset now) =>
        new() { ChosenId = chosenId, Id = id, DraftId = draftId, Text = text, Page = page, Status = WishStatus.Waiting, Actor = actor, CreatedAt = now, MovedAt = now };

    /// <returns>False if workers began with it again and again and never finished. Every try costs somebody money.</returns>
    public bool TryTake(Guid workerId, string name, DateTimeOffset now)
    {
        if (Takes >= MostTakes)
        {
            (Status, Answer, MovedAt) = (WishStatus.Cancelled, NeverFinished, now);
            return false;
        }

        (Status, DoneBy, WorkerId, RunId, Takes, MovedAt) = (WishStatus.Working, name, workerId, null, Takes + 1, now);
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

    /// <summary>The worker wants to put more text into the draft.</summary>
    public Result Write(int characters)
    {
        if (characters > MostText - Written)
        {
            return WishErrors.TooMuchText;
        }

        Written += characters;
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
    public bool TryRun(Guid designerId, string name, Guid workerId, Guid runId, DateTimeOffset now)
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

        (Status, DesignerId, DoneBy, WorkerId, RunId, Runs, MovedAt) = (WishStatus.Working, designerId, name, workerId, runId, Runs + 1, now);
        return true;
    }

    /// <summary>The run ended without an answer. It says so only if nobody else has the wish by now.</summary>
    /// <param name="why">For the person who wished. Null if it was not the fault of the wish, so another run goes on.</param>
    public void EndRun(Guid runId, string? why, DateTimeOffset now)
    {
        if (Status != WishStatus.Working || RunId != runId)
        {
            return;
        }

        if (why is null)
        {
            (Status, DoneBy, WorkerId, RunId, MovedAt) = (WishStatus.Waiting, null, null, null, now);
        }
        else
        {
            GiveUp(why, now);
        }
    }

    /// <returns>True if it waited for so long that nobody expects it any more.</returns>
    public bool EndIfOld(DateTimeOffset now)
    {
        if (Status != WishStatus.Waiting || now - MovedAt <= Freshness)
        {
            return false;
        }

        GiveUp("No AI was free for too long. Ask again if you still want it.", now);
        return true;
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
