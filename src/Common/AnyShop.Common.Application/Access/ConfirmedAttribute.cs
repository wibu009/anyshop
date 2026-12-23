using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Access;

/// <summary>
/// The person must have confirmed a moment ago that it is really them: with a passkey, or with the password while
/// the account has no passkey. A stolen session is not enough for this.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ConfirmedAttribute : Attribute
{
    /// <summary>Never accept a password.</summary>
    public bool PasskeyOnly { get; init; }

    public Error? Check(Access access, DateTimeOffset now)
    {
        if (PasskeyOnly && !access.HasPasskey)
        {
            return AccessErrors.PasskeyMissing;
        }

        var isFresh = access.Confirmation is { } confirmation && now - confirmation.At < Confirmation.Lifetime
            && (confirmation.WithPasskey || !access.HasPasskey);
        return isFresh ? null : AccessErrors.ConfirmationNeeded;
    }
}
