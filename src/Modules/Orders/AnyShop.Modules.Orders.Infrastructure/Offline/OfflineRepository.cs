using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Offline;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Infrastructure.Offline;

internal sealed class OfflineRepository(AnyShopDbContext db) : IOfflineRepository
{
    public Task<OfflineTill?> FindTillAsync(Guid id, CancellationToken ct) => db.Set<OfflineTill>().SingleOrDefaultAsync(t => t.Id == id, ct);

    public async Task<int> NextTillNumberAsync(CancellationToken ct) => 1 + (await db.Set<OfflineTill>().MaxAsync(t => (int?)t.Number, ct) ?? 0);

    public Task<OfflineSale?> FindSaleAsync(Guid id, CancellationToken ct) => db.Set<OfflineSale>().SingleOrDefaultAsync(s => s.Id == id, ct);

    public void Add(OfflineTill till) => db.Add(till);

    public void Add(OfflineSale sale) => db.Add(sale);
}
