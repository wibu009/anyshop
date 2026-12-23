using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Users;

public static class UserErrors
{
    /// <summary>One message for every reason, so it does not reveal which emails exist or are locked.</summary>
    public static readonly Error SignInFailed = Error.Invalid(
        "sign_in_failed", "The email or password is wrong. After several wrong tries, the password stops working for 15 minutes.");

    /// <summary>Only shown to someone who knows the password.</summary>
    public static readonly Error PasskeyNeeded = Error.Conflict(
        "passkey_needed", "This account has a passkey, so the password alone is not enough. Sign in with the passkey.");

    public static readonly Error WrongPassword = Error.InvalidField("password", "This password is wrong.");

    public static readonly Error SessionEnded = Error.Conflict("session_ended", "Your session has ended. Sign in again.");

    public static readonly Error NotFound = Error.NotFound("This account does not exist.");

    public static readonly Error EmailTaken = Error.InvalidField("email", "There is already an account with this email.");

    public static readonly Error EmailReserved = Error.InvalidField("email", "This address is reserved for AI agents.");

    public static readonly Error ConfirmWithPasskey = Error.Conflict(
        "passkey_needed", "This account has a passkey. Confirm with it instead of the password.");

    public static readonly Error SamePassword = Error.InvalidField("password", "Choose a password that is different from the old one.");
}
