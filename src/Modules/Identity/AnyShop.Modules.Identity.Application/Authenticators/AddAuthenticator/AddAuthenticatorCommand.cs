using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Authenticators.AddAuthenticator;

/// <summary>Replaces the app that the account had before, and its recovery codes.</summary>
/// <param name="Code">From the app, so nobody locks themselves out with an app that does not work.</param>
[SignedIn]
[Confirmed]
public sealed record AddAuthenticatorCommand(string? Code) : ICommand<AddedAuthenticator>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}

/// <param name="WaitsUntil">Empty if it is in effect now.</param>
/// <param name="RecoveryCodes">Shown this one time. The server only keeps their hashes.</param>
public sealed record AddedAuthenticator(DateTimeOffset? WaitsUntil, IReadOnlyList<string> RecoveryCodes)
{
    /// <summary>Never reveals the codes, even if someone logs it.</summary>
    public override string ToString() => nameof(AddedAuthenticator);
}
