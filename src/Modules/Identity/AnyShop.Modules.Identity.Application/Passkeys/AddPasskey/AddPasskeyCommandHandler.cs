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

namespace AnyShop.Modules.Identity.Application.Passkeys.AddPasskey;

internal sealed class AddPasskeyCommandHandler(
    IPasskeys passkeys, IPasskeyRepository stored, OwnAccount account, SensitiveChanges changes, IAuditLog audit,
    SessionDesk sessions, TimeProvider clock) : ICommandHandler<AddPasskeyCommand, ChangeOutcome>
{
    private const int MaxPasskeys = 10;

    public async Task<Result<ChangeOutcome>> HandleAsync(AddPasskeyCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var name = checks.Text(command.Name, "name", "Name", 100);
        if (checks.Error is { } error)
        {
            return error;
        }

        var locked = await account.LockAsync(ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var user = locked.Value;
        if ((await stored.GetByUserAsync(user.Id, ct)).Count >= MaxPasskeys)
        {
            return PasskeyErrors.TooMany(MaxPasskeys);
        }

        var credential = await passkeys.FinishAddingAsync(user, command.ChallengeId, command.Credential);
        if (!credential.IsSuccess)
        {
            return credential.Error;
        }

        if (await stored.FindByCredentialAsync(credential.Value.CredentialId, ct) is not null)
        {
            return PasskeyErrors.AlreadyAdded;
        }

        if (user is { IsOwner: true, IsSample: false })
        {
            var requested = await changes.RequestAsync(ChangeKind.OwnerPasskeyAdded, $"Add the passkey \"{name}\" to the account of the owner",
                new NewPasskey(user.Id, name, credential.Value), ct);
            if (!requested.IsSuccess || !requested.Value.IsApplied)
            {
                return requested;
            }
        }
        else
        {
            stored.Add(Passkey.Create(user.Id, name, credential.Value, clock.GetUtcNow()));
            audit.Record(AccountEvents.For(user, "passkey-added", $"Added the passkey \"{name}\" to {user.Email}"));
        }

        // Making the passkey also proved who the person is, so the next change does not ask again.
        await sessions.ContinueAsync(user, new Confirmation(clock.GetUtcNow(), WithPasskey: true), ct);
        return ChangeOutcome.Applied;
    }
}
