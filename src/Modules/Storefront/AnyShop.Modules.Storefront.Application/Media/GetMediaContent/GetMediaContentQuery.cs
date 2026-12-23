using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Media.GetMediaContent;

/// <summary>The picture itself. Its ID cannot be guessed, and pages and products show it to everyone anyway.</summary>
[Public]
public sealed record GetMediaContentQuery(Guid Id) : IQuery<MediaContentResponse>;

public sealed record MediaContentResponse(string ContentType, byte[] Bytes);
