using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Sessions;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Sessions;

internal sealed class SessionRepository(AnyShopDbContext db) : ISessionRepository
{
    public Task<Session?> FindAsync(Guid id, CancellationToken ct) => db.Set<Session>().SingleOrDefaultAsync(s => s.Id == id, ct);

    public Task<bool> IsKnownDeviceAsync(Guid userId, string deviceHash, CancellationToken ct) =>
        db.Set<Session>().AnyAsync(s => s.UserId == userId && s.DeviceHash == deviceHash, ct);

    public void Add(Session session) => db.Add(session);

    public Task TouchAsync(Guid id, string? address, DateTimeOffset now, CancellationToken ct) =>
        db.Set<Session>().Where(s => s.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.LastUsedAt, now).SetProperty(x => x.Address, address), ct);

    public Task ForgetAsync(DateTimeOffset before, CancellationToken ct) => db.Set<Session>().Where(s => s.LastUsedAt < before).ExecuteDeleteAsync(ct);
}
