using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Sessions;

public static class SessionErrors
{
    public static readonly Error NotFound = Error.NotFound("This device is not signed in any more.");
}
