using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Stock;

/// <summary>What the web shop can sell now. Pieces with a price of their own are only sold at the counter.</summary>
internal sealed class Availability(IReadDb db) : IAvailability
{
    public async Task<IReadOnlyDictionary<Guid, decimal>> GetAsync(IReadOnlyCollection<Guid>? variantIds, CancellationToken ct) =>
        await db.Query<StockLevel>()
            .Where(l => db.Query<Location>().Any(p => p.Id == l.LocationId && p.SellsOnline) && (variantIds == null || variantIds.Contains(l.VariantId)))
            .Select(l => new
            {
                l.VariantId,
                Quantity = l.OnHand - l.Reserved - db.Query<StockUnit>().Count(
                    u => u.VariantId == l.VariantId && u.LocationId == l.LocationId && u.Status == UnitStatus.InStock
                        && (u.Price != null || db.Query<StockReservation>().Any(r => r.UnitId == u.Id && r.ClosedAt == null))),
            })
            .Where(l => l.Quantity > 0).ToDictionaryAsync(l => l.VariantId, l => l.Quantity, ct);
}
