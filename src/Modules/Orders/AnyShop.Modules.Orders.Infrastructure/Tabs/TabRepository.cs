using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Infrastructure.Tabs;

internal sealed class TabRepository(AnyShopDbContext db) : ITabRepository
{
    public async Task<Tab?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<Tab>([id], ct);
        return await db.Set<Tab>().Include(t => t.Rounds).Include(t => t.Lines).AsSplitQuery().SingleOrDefaultAsync(t => t.Id == id, ct);
    }

    public Task<bool> IsNameTakenAsync(Guid locationId, string name, Guid exceptId, CancellationToken ct)
    {
        var key = Tab.KeyOf(name);
        return db.Set<Tab>().AnyAsync(t => t.LocationId == locationId && t.ClosedAt == null && t.Id != exceptId && t.NameKey == key, ct);
    }

    public void Add(Tab tab) => db.Add(tab);
}
