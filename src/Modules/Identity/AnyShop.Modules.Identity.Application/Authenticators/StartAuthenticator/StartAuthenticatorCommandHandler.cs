using System.Security.Cryptography;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Authenticators.StartAuthenticator;

internal sealed class StartAuthenticatorCommandHandler(IUserRepository users, ITemporaryNotes notes, ISecretBox secrets, ICurrentAccess access)
    : ICommandHandler<StartAuthenticatorCommand, AuthenticatorSetup>
{
    public const string NoteKind = "authenticator";

    /// <summary>Enough to install an app first.</summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public async Task<Result<AuthenticatorSetup>> HandleAsync(StartAuthenticatorCommand command, CancellationToken ct)
    {
        var user = (await users.FindAsync(access.Get().Actor.Id, ct))!;
        if (user.IsSample)
        {
            // Its password is public, and a second step would lock out the other agents.
            return AccessErrors.NotAllowed;
        }

        if (!secrets.IsReady)
        {
            return AuthenticatorErrors.NoKey;
        }

        var key = RandomNumberGenerator.GetBytes(TimeCodes.KeyLength);
        await notes.ClearAsync(NoteKind, user.Id.ToString(), ct);
        await notes.AddAsync(NoteKind, user.Id.ToString(), secrets.Close(SecondStep.PurposeOf(user.Id), Convert.ToBase64String(key)), Lifetime, most: 1, ct);
        var text = TimeCodes.ToText(key);
        return new AuthenticatorSetup(text, $"otpauth://totp/AnyShop:{Uri.EscapeDataString(user.Email)}?secret={text}&issuer=AnyShop");
    }
}
