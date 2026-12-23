using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application;

internal sealed class StockHistory(IReadDb db) : IStockHistory
{
    public Task<bool> AnyAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        db.Query<StockMovement>().AnyAsync(m => variantIds.Contains(m.VariantId), ct);
}
