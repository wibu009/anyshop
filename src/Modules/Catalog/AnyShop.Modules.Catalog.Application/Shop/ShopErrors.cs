using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Application.Shop;

internal static class ShopErrors
{
    public static readonly Error Closed = Error.NotFound("This web shop is closed at the moment.");

    public static readonly Error ProductNotFound = Error.NotFound("This product is not for sale any more.");
}
