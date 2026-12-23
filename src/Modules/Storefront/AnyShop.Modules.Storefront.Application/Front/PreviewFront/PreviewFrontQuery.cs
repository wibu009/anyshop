using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Front.PreviewFront;

/// <summary>The web shop as it would be after publishing a draft.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record PreviewFrontQuery(Guid DraftId) : IQuery<FrontPreviewResponse>;

public sealed record FrontPreviewResponse(FrontResponse Front, IReadOnlyList<FrontPageResponse> Pages);
