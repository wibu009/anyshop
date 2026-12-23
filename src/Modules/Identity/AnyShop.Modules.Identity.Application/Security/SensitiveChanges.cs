using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Security;

/// <summary>
/// The one path for changes that a thief would want: request, tell the owner outside the shop, wait, apply. Before
/// the first sale there is nothing to steal yet, so they apply at once.
/// </summary>
internal sealed class SensitiveChanges(
    ISecurityRepository security, IUserRepository users, IPasskeyRepository passkeys, IShopActivity shop, SecurityMessages messages,
    IAuditLog audit, ICurrentAccess access, IUnitOfWork unitOfWork, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <param name="content">Must match what <see cref="ApplyAsync"/> reads for this kind.</param>
    /// <param name="isStricter">A change that only takes something away from a thief does not have to wait.</param>
    public async Task<Result<ChangeOutcome>> RequestAsync<T>(ChangeKind kind, string summary, T content, CancellationToken ct, bool isStricter = false)
    {
        if (isStricter)
        {
            // A stricter setting never waits, and nothing that was asked for before may loosen it again later.
            foreach (var old in (await security.GetWaitingAsync(ct)).Where(c => c.Kind == kind))
            {
                old.Cancel(clock.GetUtcNow());
            }

            await unitOfWork.SaveChangesAsync(ct);
        }
        else if (await security.IsWaitingAsync(kind, ct))
        {
            return SecurityErrors.AlreadyWaiting;
        }

        var isImmediate = isStricter || !await shop.HasStartedAsync(ct);
        var change = PendingChange.Request(kind, summary, JsonSerializer.Serialize(content, Json), isImmediate, access.Get().Actor, clock.GetUtcNow());
        security.Add(change);
        audit.Record(new AuditEvent(isImmediate ? "security.changed" : "security.requested", "Security", change.Id.ToString(), summary));
        if (isImmediate)
        {
            await messages.TellOwnerAsync("A security setting changed", $"{summary}. This is in effect now.", ct);
            await ApplyAsync(change, ct);
            return ChangeOutcome.Applied;
        }

        await messages.TellOwnerAsync("A security change is waiting",
            $"Someone asked for this change in your shop: {summary}. If it was you, there is nothing to do. "
            + "If it was not you, cancel it now.", ct, change);
        await unitOfWork.SaveChangesAsync(ct);
        return new ChangeOutcome(change.EffectiveAt);
    }

    /// <summary>Puts a change into effect. The caller has locked it and saves the result.</summary>
    public async Task ApplyAsync(PendingChange change, CancellationToken ct)
    {
        switch (change.Kind)
        {
            case ChangeKind.DailyRefundLimit:
                (await security.GetAsync(ct)).ChangeDailyRefundLimit(Read<NewDailyRefundLimit>().Limit);
                break;
            case ChangeKind.NotificationEmail:
                (await security.GetAsync(ct)).ChangeNotificationEmail(Read<NewNotificationEmail>().Email);
                break;
            case ChangeKind.PayoutAccount:
                var account = Read<NewPayoutAccount>().Account;
                (await security.GetAsync(ct)).ChangePayoutAccount(account?.BankName, account?.BankCode, account?.AccountNumber, account?.Holder);
                break;
            case ChangeKind.OwnerPassword:
                var password = Read<NewPassword>();
                (await users.LockAsync(password.UserId, ct))!.ChangePassword(password.PasswordHash);
                break;
            case ChangeKind.OwnerPasskeyAdded:
                var added = Read<NewPasskey>();
                if (await passkeys.FindByCredentialAsync(added.Credential.CredentialId, ct) is null)
                {
                    passkeys.Add(Passkey.Create(added.UserId, added.Name, added.Credential, clock.GetUtcNow()));
                }

                break;
            case ChangeKind.LastOwnerPasskeyRemoved:
                var removed = Read<RemovedPasskey>();
                if ((await passkeys.GetByUserAsync(removed.UserId, ct)).SingleOrDefault(p => p.Id == removed.PasskeyId) is { } passkey)
                {
                    passkeys.Remove(passkey);
                }

                break;
            default:
                throw new InvalidOperationException($"Nothing applies the change {change.Kind}.");
        }

        change.Apply(clock.GetUtcNow());

        T Read<T>() => JsonSerializer.Deserialize<T>(change.Content, Json)!;
    }

    /// <summary>
    /// Stops a change. If the real owner has to do this, someone else is using their account, so all of its sessions
    /// end as well.
    /// </summary>
    public async Task<Result<Guid>> CancelAsync(Guid changeId, Actor actor, CancellationToken ct)
    {
        if (await security.LockChangeAsync(changeId, ct) is not { } change)
        {
            return SecurityErrors.ChangeNotFound;
        }

        var wasWaiting = change.Status == ChangeStatus.Waiting;
        var cancelled = change.Cancel(clock.GetUtcNow());
        if (!cancelled.IsSuccess)
        {
            return cancelled.Error;
        }

        if (wasWaiting)
        {
            (await users.LockAsync(change.RequestedBy.Id, ct))?.EndSessions();
            audit.Record(new AuditEvent("security.cancelled", "Security", change.Id.ToString(), $"Cancelled: {change.Summary}") { Actor = actor });
            await messages.TellOwnerAsync("A security change was cancelled",
                $"This change was cancelled: {change.Summary}. The account that asked for it was signed out everywhere.", ct);
        }

        return change.Id;
    }
}
