using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Authenticators.StartAuthenticator;

/// <summary>Makes the key for an authenticator app. It counts only after the person typed a code from the app.</summary>
[SignedIn]
[Confirmed]
public sealed record StartAuthenticatorCommand : ICommand<AuthenticatorSetup>;

/// <param name="Key">To type into the app if the camera does not work.</param>
/// <param name="Address">For the picture that the app scans. It contains the key.</param>
public sealed record AuthenticatorSetup(string Key, string Address)
{
    /// <summary>Never reveals the key, even if someone logs it.</summary>
    public override string ToString() => nameof(AuthenticatorSetup);
}
