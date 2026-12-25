using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Front.GetFront;

/// <param name="ForOrder">
/// Somebody follows an order. The staff also take orders while the web shop is closed, so its customers still see their
/// order, in the look of the shop but without its pages and products.
/// </param>
[Public]
public sealed record GetFrontQuery(bool ForOrder = false) : IQuery<FrontResponse>;
