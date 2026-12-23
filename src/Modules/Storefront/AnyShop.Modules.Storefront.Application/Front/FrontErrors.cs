using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Application.Front;

internal static class FrontErrors
{
    public static readonly Error Closed = Error.NotFound("This web shop is closed at the moment.");

    public static readonly Error PageNotFound = Error.NotFound("This page does not exist.");
}
