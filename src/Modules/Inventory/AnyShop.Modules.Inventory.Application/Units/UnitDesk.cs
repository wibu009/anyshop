using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Units;

/// <summary>Finds one piece and locks its variant, as everything that changes a piece must.</summary>
internal sealed class UnitDesk(IReadDb db, IStockRepository stock, ICatalog catalog, ICurrentAccess access)
{
    public static readonly Error NotFound = Error.NotFound("This piece does not exist.");

    public UnitResponse Show(StockUnit unit) => UnitResponse.From(unit, access.Get());

    /// <returns>Null if the piece does not exist, or is at a location where the account does not work.</returns>
    public async Task<StockUnit?> LockAsync(Guid id, CancellationToken ct)
    {
        if (await db.Query<StockUnit>().Where(u => u.Id == id).Select(u => (Guid?)u.VariantId).SingleOrDefaultAsync(ct) is not { } variantId)
        {
            return null;
        }

        await catalog.LockVariantsAsync([variantId], ct);
        var unit = (await stock.GetUnitsAsync([id], ct)).Single();
        return access.Get().CanUse(unit.LocationId) ? unit : null;
    }
}
