using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Access;

public static class AccessErrors
{
    public static readonly Error NotAllowed = Error.Forbidden("Your role does not allow this. Ask the owner of the shop.");

    public static readonly Error OwnerOnly = Error.Forbidden("Only the owner of the shop can do this.");

    public static readonly Error PeopleOnly = Error.Forbidden("Only a person can do this.");

    /// <summary>The web app answers this code by asking for the passkey or password, and then sends the request again.</summary>
    public static readonly Error ConfirmationNeeded = new(
        "confirmation_needed", "Confirm first that it is you.", ErrorType.Forbidden);

    public static readonly Error Stopped = Error.Conflict(
        "shop_stopped", "The owner has stopped refunds, prices and settings, because something may be wrong. Selling goes on.");

    public static readonly Error PasskeyMissing = new(
        "passkey_missing", "This change needs a passkey. Add one to your account first.", ErrorType.Forbidden);
}
