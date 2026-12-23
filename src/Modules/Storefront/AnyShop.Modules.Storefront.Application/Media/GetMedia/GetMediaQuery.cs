using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Media.GetMedia;

/// <param name="Before">The last picture of the previous page.</param>
[Requires(Permission.ManageProducts, Permission.PrepareConfiguration)]
public sealed record GetMediaQuery(Guid? Before) : IQuery<IReadOnlyList<MediaResponse>>;
