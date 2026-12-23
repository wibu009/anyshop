using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Passkeys.RemovePasskey;

/// <summary>
/// Removing a lost device works at once. Only the owner's last passkey waits, because without any the password alone
/// is enough again.
/// </summary>
internal sealed class RemovePasskeyCommandHandler(
    IPasskeyRepository stored, IUserRepository users, SensitiveChanges changes, SecurityMessages messages, IAuditLog audit, ICurrentAccess access)
    : ICommandHandler<RemovePasskeyCommand, ChangeOutcome>
{
    public async Task<Result<ChangeOutcome>> HandleAsync(RemovePasskeyCommand command, CancellationToken ct)
    {
        var user = (await users.LockAsync(access.Get().Actor.Id, ct))!;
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

        return ChangeOutcome.Applied;
    }
}
