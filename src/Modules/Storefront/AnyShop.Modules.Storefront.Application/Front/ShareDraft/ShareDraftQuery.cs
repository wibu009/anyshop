using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Front.ShareDraft;

/// <summary>Makes a link that shows the web shop with this draft, for a short time and without an account.</summary>
/// <param name="EventKey">Shows this event. Without one, the link shows the normal look.</param>
[Requires(Permission.PrepareConfiguration)]
public sealed record ShareDraftQuery(Guid DraftId, string? EventKey = null) : IQuery<SharedDraftResponse>;

/// <param name="Token">Whoever has it sees the draft until it ends, and nothing else.</param>
public sealed record SharedDraftResponse(string Token, DateTimeOffset EndsAt);
