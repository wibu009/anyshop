using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Sessions;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Security;

namespace AnyShop.Modules.Identity.Application.Authenticators.RemoveAuthenticator;

/// <summary>
/// For the owner it waits like removing the last passkey, because the password alone would be enough again. With a
/// passkey there is nothing to wait for. All other sessions end, because one of them may be open on a lost phone.
/// </summary>
internal sealed class RemoveAuthenticatorCommandHandler(
    IAuthenticatorRepository authenticators, OwnAccount account, SensitiveChanges changes, SecurityMessages messages, SessionDesk sessions,
    ICurrentAccess access, IAuditLog audit) : ICommandHandler<RemoveAuthenticatorCommand, ChangeOutcome>
{
    public async Task<Result<ChangeOutcome>> HandleAsync(RemoveAuthenticatorCommand command, CancellationToken ct)
    {
        var locked = await account.LockAsync(ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var user = locked.Value;
        if (await authenticators.FindAsync(user.Id, ct) is not { } authenticator)
        {
            return AuthenticatorErrors.NotFound;
        }

        if (user.IsOwner && !access.Get().HasPasskey)
        {
            return await changes.RequestAsync(ChangeKind.OwnerAuthenticatorRemoved, "Remove the authenticator app of the owner",
                new RemovedAuthenticator(user.Id, authenticator.AddedAt), ct);
        }

        authenticators.Remove(authenticator);
        audit.Record(AccountEvents.For(user, "authenticator-removed", $"Removed the authenticator app from {user.Email}"));
        await messages.TellAsync(user, "An authenticator app was removed", $"The authenticator app was removed from the account {user.Email}.", ct);
        user.EndSessions();
        await sessions.ContinueAsync(user, access.Get().Confirmation, ct);
        return ChangeOutcome.Applied;
    }
}
