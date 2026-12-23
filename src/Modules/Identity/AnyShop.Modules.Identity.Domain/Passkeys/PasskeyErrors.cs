using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Passkeys;

public static class PasskeyErrors
{
    public static readonly Error NotFound = Error.NotFound("This passkey does not exist.");

    /// <summary>One message for every reason, so it does not help someone who is trying things out.</summary>
    public static readonly Error Refused = Error.Invalid(
        "passkey_refused", "The passkey was not accepted. Try again, and use a passkey that belongs to this shop.");

    public static readonly Error AlreadyAdded = Error.Conflict("passkey_exists", "This passkey was already added.");

    public static Error TooMany(int max) => Error.Conflict("too_many_passkeys", $"An account can have at most {max} passkeys. Remove one first.");
}
