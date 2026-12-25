using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Authenticators;

public static class AuthenticatorErrors
{
    /// <summary>Only shown to someone who knows the password.</summary>
    public static readonly Error CodeNeeded = Error.Conflict("code_needed", "Enter the code from your authenticator app.");

    public static readonly Error CodeWrong = Error.InvalidField(
        "code", "This code is wrong, too old or already used. Wait for the next one. If it keeps failing, check the clock of the phone.");

    public static readonly Error Unreadable = Error.Conflict("code_unreadable",
        "The server has a new key and cannot check these codes any more. Use a recovery code or a passkey, and then set up the app again.");

    public static readonly Error NotStarted = Error.Conflict("setup_expired", "This took too long. Start again with a new code to scan.");

    public static readonly Error NotFound = Error.NotFound("This account has no authenticator app.");

    public static readonly Error NoKey = Error.Conflict(
        "no_key", "The server has no key to encrypt secrets with. Set Secrets:Key, as the README describes.");
}
