using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Tables;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Infrastructure.Tables;

internal sealed class TableRepository(AnyShopDbContext db) : ITableRepository
{
    public Task<TableCode?> FindAsync(string code, CancellationToken ct) => db.Set<TableCode>().SingleOrDefaultAsync(c => c.Code == code && c.EndedAt == null, ct);

    public async Task<IReadOnlyList<TableCode>> GetCodesAsync(Guid locationId, CancellationToken ct) =>
        await db.Set<TableCode>().Where(c => c.LocationId == locationId && c.EndedAt == null).OrderBy(c => c.Id).ToListAsync(ct);

    public Task<TableCode?> FindCodeAsync(Guid id, CancellationToken ct) => db.Set<TableCode>().SingleOrDefaultAsync(c => c.Id == id, ct);

    public async Task<GuestRequest?> LockRequestAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<GuestRequest>([id], ct);
        return await db.Set<GuestRequest>().SingleOrDefaultAsync(r => r.Id == id, ct);
    }

    public Task<int> CountWaitingAsync(Guid tableCodeId, CancellationToken ct) =>
        db.Set<GuestRequest>().CountAsync(r => r.TableCodeId == tableCodeId && r.Status == GuestRequestStatus.Waiting, ct);

    public void Add(TableCode code) => db.Add(code);

    public void Add(GuestRequest request) => db.Add(request);

    public Task ForgetWaitingAsync(Guid tableCodeId, CancellationToken ct) =>
        db.Set<GuestRequest>().Where(r => r.TableCodeId == tableCodeId && r.Status == GuestRequestStatus.Waiting).ExecuteDeleteAsync(ct);

    public Task ForgetRequestsAsync(DateTimeOffset before, CancellationToken ct) =>
        db.Set<GuestRequest>().Where(r => r.CreatedAt < before).ExecuteDeleteAsync(ct);
}
