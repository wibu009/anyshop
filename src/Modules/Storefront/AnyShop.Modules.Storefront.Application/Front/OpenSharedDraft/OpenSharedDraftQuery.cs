using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Storefront.Application.Front.PreviewFront;

namespace AnyShop.Modules.Storefront.Application.Front.OpenSharedDraft;

/// <summary>What somebody with a link to a draft sees.</summary>
[Public]
public sealed record OpenSharedDraftQuery(string? Token) : IQuery<OpenedDraftResponse>;

public sealed record OpenedDraftResponse(FrontPreviewResponse Draft, DateTimeOffset EndsAt);
