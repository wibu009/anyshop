using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Infrastructure.GoodsReceipts;

internal sealed class GoodsReceiptRepository(AnyShopDbContext db) : IGoodsReceiptRepository
{
    public Task<GoodsReceipt?> FindAsync(Guid id, CancellationToken ct) =>
        db.Set<GoodsReceipt>().SingleOrDefaultAsync(r => r.Id == id, ct);

    public void Add(GoodsReceipt receipt) => db.Add(receipt);
}
