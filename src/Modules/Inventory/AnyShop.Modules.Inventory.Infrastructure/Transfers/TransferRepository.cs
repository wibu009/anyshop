using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.Transfers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Infrastructure.Transfers;

internal sealed class TransferRepository(AnyShopDbContext db) : ITransferRepository
{
    public Task<StockTransfer?> FindAsync(Guid id, CancellationToken ct) => db.Set<StockTransfer>().Include(t => t.Lines).SingleOrDefaultAsync(t => t.Id == id, ct);

    public void Add(StockTransfer transfer) => db.Add(transfer);
}
