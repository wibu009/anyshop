using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Auditing;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Auditing;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Security.GetSecurity;

internal sealed class GetSecurityQueryHandler(
    IReadDb db, SecurityMessages messages, IMessageChannel channel, IShopActivity shop, IPayoutAccount payout, IActorNames actorNames, IAuditStorage storage)
    : IQueryHandler<GetSecurityQuery, SecurityResponse>
{
    private const int MaxItems = 50;

    public async Task<Result<SecurityResponse>> HandleAsync(GetSecurityQuery query, CancellationToken ct)
    {
        var limit = await db.Query<ShopSecurity>().Select(s => s.DailyRefundLimit).SingleAsync(ct);
        var changes = await db.Query<PendingChange>()
            .OrderByDescending(c => c.Status == ChangeStatus.Waiting).ThenByDescending(c => c.RequestedAt).Take(MaxItems)
            .Select(c => new { c.Id, c.Summary, c.Status, c.RequestedBy, c.RequestedAt, c.EffectiveAt, c.ClosedAt }).ToListAsync(ct);
        var names = await actorNames.LoadAsync(changes.Select(c => c.RequestedBy), ct);
        // Staff get messages about their own accounts. Those would push out the ones that matter here.
        var sent = await db.Query<Notification>().Where(n => !db.Query<User>().Any(u => u.Email == n.Recipient && !u.IsOwner))
            .OrderByDescending(n => n.CreatedAt).Take(MaxItems)
            .Select(n => new MessageResponse(n.Id, n.Subject, n.Body, n.CreatedAt, n.SentAt)).ToListAsync(ct);
        var copy = await db.Query<AuditCopy>().SingleOrDefaultAsync(c => c.StorageHash == storage.AddressHash, ct);
        return new SecurityResponse(limit, await messages.GetAddressAsync(ct), channel.IsConfigured, await shop.HasStartedAsync(ct),
            await payout.GetAsync(ct),
            changes.ConvertAll(c => new PendingChangeResponse(
                c.Id, c.Summary, c.Status.ToString(), names[c.RequestedBy], c.RequestedAt, c.EffectiveAt, c.ClosedAt)), sent,
            storage.Host is { } host ? new AuditCopyResponse(host, copy?.SentAt, copy?.FailingSince) : null);
    }
}
