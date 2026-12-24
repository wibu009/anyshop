using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Wishes.GetDraftActivity;

/// <summary>Small enough to ask every few seconds while a draft is open in the designer.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record GetDraftActivityQuery(Guid DraftId) : IQuery<DraftActivityResponse>;

/// <param name="Wishes">The last ones. The newest comes first.</param>
/// <param name="Designer">Whether the server has an AI of its own that does the next wish.</param>
public sealed record DraftActivityResponse(int Revision, bool IsOpen, IReadOnlyList<WishResponse> Wishes, DesignerState Designer);

public enum DesignerState
{
    /// <summary>A worker outside has to run.</summary>
    None,
    Ready,

    /// <summary>It is set up and cannot work. The owner reads why on the page "AI designer".</summary>
    Stopped,

    /// <summary>It did as many wishes as the owner allows in a day.</summary>
    DoneForToday,
}

public sealed record WishResponse(Guid Id, string Text, string Status, string? Answer, DateTimeOffset CreatedAt, DateTimeOffset MovedAt);
