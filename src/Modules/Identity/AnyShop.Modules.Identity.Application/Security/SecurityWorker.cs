using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Auditing;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Identity.Application.Security;

internal sealed partial class SecurityWorker(
    ISecurityRepository security, ISessionRepository sessions, INotificationQueue queue, SensitiveChanges changes, SecurityMessages messages, IMessageChannel channel,
    IAuditLog audit, IUnitOfWork unitOfWork, SecurityLinks links, AuditCopier copier, IEmergency emergency, UnusualWork unusual, TimeProvider clock, ILogger<SecurityWorker> logger) : ISecurityWorker
{
    public async Task ApplyDueChangesAsync(CancellationToken ct)
    {
        // Every server looks here, so all of them know it within seconds.
        if (await emergency.IsStoppedAsync(ct))
        {
            return;
        }

        foreach (var id in await security.GetDueChangeIdsAsync(clock.GetUtcNow(), ct))
        {
            await unitOfWork.InTransactionAsync<bool>("account-security", async () =>
            {
                // Checked again under the lock: the owner may have cancelled it at the last moment.
                var now = clock.GetUtcNow();
                if (await security.LockChangeAsync(id, ct) is { } change && change.IsDue(now)
                    && (!channel.IsConfigured || now >= change.RequestedAt + PendingChange.LongestDelay || await security.WasReportedAsync(id, ct)))
                {
                    audit.Record(new AuditEvent("security.applied", "Security", change.Id.ToString(), $"In effect: {change.Summary}") { Actor = Actor.System });
                    await messages.TellOwnerAsync("A security change is in effect", $"This change is in effect now: {change.Summary}.", ct);
                    await changes.ApplyAsync(change, ct);
                }

                return true;
            }, ct);
        }
    }

    public Task<bool> CopyAuditLogAsync(CancellationToken ct) => copier.SendNextAsync(ct);

    public Task LookForUnusualAsync(CancellationToken ct) => unusual.LookAsync(ct);

    public Task ForgetOldSessionsAsync(CancellationToken ct) => sessions.ForgetAsync(clock.GetUtcNow() - Session.Remembered, ct);

    public async Task<bool> SendNextMessageAsync(CancellationToken ct)
    {
        if (!channel.IsConfigured)
        {
            return false;
        }

        string? link = null;
        DateTimeOffset? effectiveAt = null;
        Notification? next = null;
        await unitOfWork.InTransactionAsync<bool>("account-security", async () =>
        {
            next = await queue.LockNextAsync(clock.GetUtcNow(), ct);
            if (next is not null)
            {
                var token = next.PendingChangeId is null ? null : CancelTokens.Generate();
                link = token is null ? null : links.Cancel(token);
                next.StartAttempt(token is null ? null : CancelTokens.Hash(token), clock.GetUtcNow());
                if (next.PendingChangeId is { } changeId && await security.LockChangeAsync(changeId, ct) is { } change)
                {
                    change.GiveTimeFrom(clock.GetUtcNow());
                    effectiveAt = change.EffectiveAt;
                }
            }

            return true;
        }, ct);
        if (next is null)
        {
            return false;
        }

        try
        {
            await channel.SendAsync(next.Recipient, $"AnyShop: {next.Subject}", link is null
                ? next.Body : $"{next.Body}\n\nIt takes effect on {effectiveAt!.Value.UtcDateTime:yyyy-MM-dd HH:mm} UTC.\n\nCancel the change: {link}", ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // The type is enough to find the cause. The text could contain the address or the server's answer.
            LogFailed(next.Id, next.Attempts, e.GetType().Name);
            return true;
        }

        next.Finish(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    [LoggerMessage(LogLevel.Warning, "Message {Id} could not be sent, attempt {Attempt}: {Reason}")]
    private partial void LogFailed(Guid id, int attempt, string reason);
}
