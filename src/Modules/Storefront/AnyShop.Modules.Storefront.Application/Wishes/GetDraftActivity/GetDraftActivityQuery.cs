using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Wishes.GetDraftActivity;

/// <summary>Small enough to ask every few seconds while a draft is open in the designer.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record GetDraftActivityQuery(Guid DraftId) : IQuery<DraftActivityResponse>;

/// <param name="Wishes">The last ones. The newest comes first.</param>
public sealed record DraftActivityResponse(int Revision, bool IsOpen, IReadOnlyList<WishResponse> Wishes);

/// <param name="By">The AI that does it or did it, or was asked to.</param>
/// <param name="Steps">What it did, the oldest first. Only for the newest wish, because people watch that one.</param>
public sealed record WishResponse(Guid Id, string Text, string Status, string? Answer, string? By, DateTimeOffset CreatedAt, DateTimeOffset MovedAt)
{
    public IReadOnlyList<StepResponse> Steps { get; init; } = [];

    /// <summary>An AI in the server works on it, which says every few seconds that it is alive.</summary>
    public bool IsInShop { get; init; }
}

public sealed record StepResponse(DateTimeOffset At, string Text)
{
    /// <summary>Of one wish. An AI on another computer could write thousands.</summary>
    internal const int Most = 100;
}

/// <summary>Whom one can ask. People who design see names and nothing about keys.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record GetDesignTeamQuery : IQuery<IReadOnlyList<TeamMemberResponse>>;

public sealed record TeamMemberResponse(Guid Id, string Name, string Style, DesignerState State);

public enum DesignerState
{
    Ready,

    /// <summary>It works on a wish. The next one waits.</summary>
    Busy,

    /// <summary>It did as many wishes as the owner allows in a day.</summary>
    DoneForToday,

    /// <summary>The owner gave it a break.</summary>
    Paused,

    /// <summary>It cannot work. The owner reads why on the page "AI".</summary>
    Stopped,
}
