using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Stock;

/// <summary>What the web shop can sell now. Pieces with a price of their own are only sold at the counter.</summary>
internal sealed class Availability(IReadDb db, ICatalog catalog, Batches batches) : IAvailability
{
    /// <summary>What is made when somebody orders it is never sold out. Everybody who asks limits this to what one order can have.</summary>
    private const decimal Plenty = 1_000_000;

    public async Task<IReadOnlyDictionary<Guid, decimal>> GetAsync(IReadOnlyCollection<Guid>? variantIds, CancellationToken ct, Guid? locationId = null)
    {
        var bundles = await catalog.GetBundlesAsync(variantIds, ct);
        var asked = variantIds;
        variantIds = asked is null ? null : [.. asked.Concat(bundles.SelectMany(b => b).Select(p => p.PartId)).Distinct()];
        var today = await batches.GetTodayAsync(ct);
        var available = await db.Query<StockLevel>()
            .Where(l => db.Query<Location>().Any(p => p.Id == l.LocationId && (locationId == null ? p.SellsOnline : p.Id == locationId)) && (variantIds == null || variantIds.Contains(l.VariantId)))
            .Select(l => new
            {
                l.VariantId,
                // Nobody sells what has expired (rule 2.16).
                Quantity = l.OnHand - l.Reserved - db.Query<StockBatch>().Where(b => b.VariantId == l.VariantId && b.LocationId == l.LocationId && b.ExpiresOn < today).Sum(b => b.OnHand) - db.Query<StockUnit>().Count(
                    u => u.VariantId == l.VariantId && u.LocationId == l.LocationId && u.Status == UnitStatus.InStock
                        && (u.Price != null || db.Query<StockReservation>().Any(r => r.UnitId == u.Id && r.ClosedAt == null))),
            })
            .Where(l => l.Quantity > 0).ToDictionaryAsync(l => l.VariantId, l => l.Quantity, ct);
        // As many boxes as the part that runs out first is enough for (rule 2.17).
        foreach (var bundle in bundles)
        {
            if (bundle.Min(p => Math.Floor(available.GetValueOrDefault(p.PartId) / p.Amount)) is > 0 and var boxes)
            {
                available[bundle.Key] = boxes;
            }
        }

        foreach (var id in await catalog.GetWithoutStockAsync(asked, ct))
        {
            available[id] = Plenty;
        }

        return available;
    }

    public async Task<IReadOnlyDictionary<Guid, Preorder>> GetPreordersAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct)
    {
        var offered = await catalog.GetPreordersAsync(variantIds, ct);
        if (offered.Count == 0)
        {
            return offered;
        }

        var (ids, today) = (offered.Keys.ToList(), await batches.GetTodayAsync(ct));
        // What others have ordered already without the goods.
        var waiting = await db.Query<StockLevel>().Where(l => ids.Contains(l.VariantId) && db.Query<Location>().Any(p => p.Id == l.LocationId && p.SellsOnline))
            .Select(l => new { l.VariantId, Missing = l.Reserved + db.Query<StockBatch>().Where(b => b.VariantId == l.VariantId && b.LocationId == l.LocationId && b.ExpiresOn < today).Sum(b => b.OnHand) - l.OnHand })
            .Where(l => l.Missing > 0).ToDictionaryAsync(l => l.VariantId, l => l.Missing, ct);
        return offered.Select(o => (o.Key, Left: o.Value with { Most = o.Value.Most - waiting.GetValueOrDefault(o.Key) })).Where(o => o.Left.Most > 0).ToDictionary(o => o.Key, o => o.Left);
    }
}
