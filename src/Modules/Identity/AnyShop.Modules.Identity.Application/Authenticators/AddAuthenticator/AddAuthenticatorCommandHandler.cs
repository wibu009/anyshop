using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Authenticators.StartAuthenticator;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Sessions;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Security;

namespace AnyShop.Modules.Identity.Application.Authenticators.AddAuthenticator;

internal sealed class AddAuthenticatorCommandHandler(
    IAuthenticatorRepository authenticators, ITemporaryNotes notes, ISecretBox secrets, OwnAccount account, SensitiveChanges changes, SecurityMessages messages, SessionDesk sessions,
    ICurrentAccess access, IAuditLog audit, IUnitOfWork unitOfWork, TimeProvider clock) : ICommandHandler<AddAuthenticatorCommand, AddedAuthenticator>
{
    public async Task<Result<AddedAuthenticator>> HandleAsync(AddAuthenticatorCommand command, CancellationToken ct)
    {
        var locked = await account.LockAsync(ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var user = locked.Value;
        if (user.IsSample)
        {
            return AccessErrors.NotAllowed;
        }

        var note = await notes.FindLatestAsync(StartAuthenticatorCommandHandler.NoteKind, user.Id.ToString(), ct);
        if (note?.Text is not { } sealedKey || secrets.Open(SecondStep.PurposeOf(user.Id), sealedKey) is not { } key)
        {
            return AuthenticatorErrors.NotStarted;
        }

        var now = clock.GetUtcNow();
        if (TimeCodes.FindStep(Convert.FromBase64String(key), RecoveryCodes.Normalize(command.Code), now, after: 0) is not { } step)
        {
            return AuthenticatorErrors.CodeWrong;
        }

        var codes = RecoveryCodes.Generate();
        var hashes = codes.Select(RecoveryCodes.Hash).ToList();
        if (user.IsOwner)
        {
            var requested = await changes.RequestAsync(ChangeKind.OwnerAuthenticatorAdded, "Add an authenticator app to the account of the owner",
                new NewAuthenticator(user.Id, sealedKey, step, hashes), ct);
            if (!requested.IsSuccess)
            {
                return requested.Error;
            }

            if (!requested.Value.IsApplied)
            {
                await notes.ClearAsync(StartAuthenticatorCommandHandler.NoteKind, user.Id.ToString(), ct);
                return new AddedAuthenticator(requested.Value.WaitsUntil, codes);
            }
        }
        else
        {
            if (await authenticators.FindAsync(user.Id, ct) is { } old)
            {
                authenticators.Remove(old);
                await unitOfWork.SaveChangesAsync(ct);
                // One of them may be open on the lost phone.
                user.EndSessions();
            }

            authenticators.Add(Authenticator.Create(user.Id, sealedKey, step, hashes, now));
            audit.Record(AccountEvents.For(user, "authenticator-added", $"Added an authenticator app to {user.Email}"));
            await messages.TellAsync(user, "An authenticator app was added",
                $"From now on, the account {user.Email} needs a code from the authenticator app that was just added. If this was not you, ask the owner of the shop at once to reset your sign-in.", ct);
        }

        await notes.ClearAsync(StartAuthenticatorCommandHandler.NoteKind, user.Id.ToString(), ct);
        await sessions.ContinueAsync(user, access.Get().Confirmation, ct);
        return new AddedAuthenticator(WaitsUntil: null, codes);
    }
}
