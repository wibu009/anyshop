using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Wishes.GetDraftActivity;

/// <summary>Small enough to ask every few seconds while a draft is open in the designer.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record GetDraftActivityQuery(Guid DraftId) : IQuery<DraftActivityResponse>;

/// <param name="Wishes">The last ones. The newest comes first.</param>
public sealed record DraftActivityResponse(int Revision, bool IsOpen, IReadOnlyList<WishResponse> Wishes);

/// <param name="By">The AI employee that does it, or was asked to.</param>
public sealed record WishResponse(Guid Id, string Text, string Status, string? Answer, string? By, DateTimeOffset CreatedAt, DateTimeOffset MovedAt);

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

    /// <summary>It cannot work. The owner reads why on the page "AI employees".</summary>
    Stopped,
}
