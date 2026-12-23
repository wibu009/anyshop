using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Units;

/// <summary>Finds one piece and locks its variant, as everything that changes a piece must.</summary>
internal sealed class UnitDesk(IReadDb db, IStockRepository stock, ICatalog catalog)
{
    public static readonly Error NotFound = Error.NotFound("This piece does not exist.");

    public async Task<StockUnit?> LockAsync(Guid id, CancellationToken ct)
    {
        if (await db.Query<StockUnit>().Where(u => u.Id == id).Select(u => (Guid?)u.VariantId).SingleOrDefaultAsync(ct) is not { } variantId)
        {
            return null;
        }

        await catalog.LockVariantsAsync([variantId], ct);
        return (await stock.GetUnitsAsync([id], ct)).Single();
    }
}
