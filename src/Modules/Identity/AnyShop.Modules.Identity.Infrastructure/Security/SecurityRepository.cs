using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Security;

internal sealed class SecurityRepository(AnyShopDbContext db) : ISecurityRepository, INotificationQueue
{
    public Task<ShopSecurity> GetAsync(CancellationToken ct) => db.Set<ShopSecurity>().SingleAsync(ct);

    public Task<PendingChange?> FindChangeAsync(Guid id, CancellationToken ct) => db.Set<PendingChange>().SingleOrDefaultAsync(c => c.Id == id, ct);

    public async Task<PendingChange?> LockChangeAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<PendingChange>([id], ct);
        return await FindChangeAsync(id, ct);
    }

    public Task<Guid?> FindChangeByTokenAsync(string tokenHash, CancellationToken ct) =>
        db.Set<Notification>().Where(n => n.CancelTokenHashes.Contains(tokenHash)).Select(n => n.PendingChangeId).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<PendingChange>> GetWaitingAsync(CancellationToken ct) =>
        await db.Set<PendingChange>().Where(c => c.Status == ChangeStatus.Waiting).ToListAsync(ct);

    public Task<bool> WasReportedAsync(Guid changeId, CancellationToken ct) =>
        db.Set<Notification>().AnyAsync(n => n.PendingChangeId == changeId && n.SentAt != null, ct);

    public Task<bool> IsWaitingAsync(ChangeKind kind, CancellationToken ct) =>
        db.Set<PendingChange>().AnyAsync(c => c.Kind == kind && c.Status == ChangeStatus.Waiting, ct);

    public async Task<IReadOnlyList<Guid>> GetDueChangeIdsAsync(DateTimeOffset now, CancellationToken ct) =>
        await db.Set<PendingChange>().Where(c => c.Status == ChangeStatus.Waiting && c.EffectiveAt <= now).OrderBy(c => c.EffectiveAt)
            .Select(c => c.Id).ToListAsync(ct);

    public async Task<Notification?> LockNextAsync(DateTimeOffset now, CancellationToken ct) =>
        // LINQ cannot skip rows that another worker has locked.
        (await db.Set<Notification>().FromSql(
            $"SELECT * FROM notifications WHERE next_attempt_at <= {now} ORDER BY next_attempt_at LIMIT 1 FOR UPDATE SKIP LOCKED")
            .ToListAsync(ct)).SingleOrDefault();

    public void Add(ShopSecurity security) => db.Add(security);

    public void Add(PendingChange change) => db.Add(change);

    public void Add(Notification notification) => db.Add(notification);
}
