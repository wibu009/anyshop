using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Security;

public static class SecurityErrors
{
    public static readonly Error ChangeNotFound = Error.NotFound("This change does not exist, or the link is not valid.");

    public static readonly Error AlreadyWaiting = Error.Conflict(
        "change_waiting", "A change of the same kind is already waiting. Cancel it first.");

    public static readonly Error AlreadyApplied = Error.Conflict(
        "change_applied", "This change is already in effect, so it cannot be cancelled any more.");
}
