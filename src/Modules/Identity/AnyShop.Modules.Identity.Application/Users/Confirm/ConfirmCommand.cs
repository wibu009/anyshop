using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users.Confirm;

/// <summary>Proves that the person is still there. Allows sensitive changes for a few minutes.</summary>
/// <param name="Password">Only for an account without a passkey.</param>
/// <param name="Code">Together with the password, if the account has an authenticator app.</param>
[SignedIn]
public sealed record ConfirmCommand(Guid? ChallengeId, string? Credential, string? Password, string? Code = null) : ICommand<Guid>
{
    /// <summary>Never reveals the password, even if someone logs the command.</summary>
    public override string ToString() => nameof(ConfirmCommand);
}
