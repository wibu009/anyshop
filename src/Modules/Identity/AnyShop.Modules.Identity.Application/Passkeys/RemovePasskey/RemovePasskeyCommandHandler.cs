using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Sessions;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Passkeys.RemovePasskey;

/// <summary>
/// Removing a lost device works at once. Only the owner's last passkey waits, because without any the password alone
/// is enough again. All other sessions end, because one of them may be open on the lost device.
/// </summary>
internal sealed class RemovePasskeyCommandHandler(
    IPasskeyRepository stored, OwnAccount account, SensitiveChanges changes, SecurityMessages messages, IAuditLog audit,
    ICurrentAccess access, SessionDesk sessions)
    : ICommandHandler<RemovePasskeyCommand, ChangeOutcome>
{
    public async Task<Result<ChangeOutcome>> HandleAsync(RemovePasskeyCommand command, CancellationToken ct)
    {
        var locked = await account.LockAsync(ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var user = locked.Value;
        var passkeys = await stored.GetByUserAsync(user.Id, ct);
        if (passkeys.SingleOrDefault(p => p.Id == command.Id) is not { } passkey)
        {
            return PasskeyErrors.NotFound;
        }

        if (user.IsSample)
        {
            return AccessErrors.NotAllowed;
        }

        if (user.IsOwner && passkeys.Count == 1)
        {
            return await changes.RequestAsync(ChangeKind.LastOwnerPasskeyRemoved, $"Remove the last passkey \"{passkey.Name}\" of the owner",
                new RemovedPasskey(user.Id, passkey.Id), ct);
        }

        stored.Remove(passkey);
        audit.Record(AccountEvents.For(user, "passkey-removed", $"Removed the passkey \"{passkey.Name}\" from {user.Email}"));
        if (user.IsOwner)
        {
            await messages.TellOwnerAsync("A passkey was removed", $"The passkey \"{passkey.Name}\" was removed from the account of the owner.", ct);
        }

        user.EndSessions();
        await sessions.ContinueAsync(user, access.Get().Confirmation, ct);
        return ChangeOutcome.Applied;
    }
}
