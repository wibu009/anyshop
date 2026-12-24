using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Application.Front;

internal static class FrontErrors
{
    public static readonly Error Closed = Error.NotFound("This web shop is closed at the moment.");

    public static readonly Error PageNotFound = Error.NotFound("This page does not exist.");

    public static readonly Error NoDraft = Error.NotFound("This draft does not exist or is closed.");
    public static readonly Error NoEvent = Error.NotFound("The draft has no such event. Use the key of one of its events.");
    public static readonly Error LinkEnded = Error.NotFound("This link is wrong or too old, or the draft is closed. Ask for a new one.");
    public static readonly Error NoKey = Error.Conflict("no_key", "The server has no key to make links with. Set Secrets:Key, see docs/OPERATIONS.md.");
}
