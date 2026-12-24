using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Reorder;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Reorder.GetStockToReview;

internal sealed class GetStockToReviewQueryHandler(IReadDb db, ICatalog catalog, TimeProvider clock) : IQueryHandler<GetStockToReviewQuery, StockToReview>
{
    private const int PageSize = 200;

    public async Task<Result<StockToReview>> HandleAsync(GetStockToReviewQuery query, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(query.Days is >= 7 and <= 365, "days", "Look back 7 to 365 days.");
        if (checks.Error is { } error)
        {
            return error;
        }

        // Whole products, so all their locations are on the same page.
        var ids = await db.Query<StockLevel>().Where(l => query.After == null || l.VariantId.CompareTo(query.After.Value) > 0)
            .Select(l => l.VariantId).Distinct().OrderBy(id => id).Take(PageSize).ToListAsync(ct);
        var variants = await catalog.GetVariantsAsync(ids, ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var since = clock.GetUtcNow().AddDays(-query.Days);
        var sold = await db.Query<StockMovement>()
            .Where(m => ids.Contains(m.VariantId) && m.CreatedAt >= since && (m.Reason == MovementReason.Sale || m.Reason == MovementReason.Return))
            .GroupBy(m => new { m.VariantId, m.LocationId }).Select(g => new { g.Key, Quantity = -g.Sum(m => m.Quantity) })
            .ToDictionaryAsync(g => (g.Key.VariantId, g.Key.LocationId), g => g.Quantity, ct);
        var first = await db.Query<StockMovement>().Where(m => ids.Contains(m.VariantId))
            .GroupBy(m => new { m.VariantId, m.LocationId }).Select(g => new { g.Key, At = g.Min(m => m.CreatedAt) })
            .ToDictionaryAsync(g => (g.Key.VariantId, g.Key.LocationId), g => g.At, ct);
        var open = (await db.Query<ReorderSuggestion>().Where(s => ids.Contains(s.VariantId) && s.Status == SuggestionStatus.Open)
            .Select(s => new { s.VariantId, s.LocationId }).ToListAsync(ct)).Select(s => (s.VariantId, s.LocationId)).ToHashSet();
        var levels = await db.Query<StockLevel>().Where(l => ids.Contains(l.VariantId))
            .Join(db.Query<Location>(), l => l.LocationId, l => l.Id, (level, location) => new { Level = level, location.Name })
            .OrderBy(x => x.Level.VariantId).ThenBy(x => x.Name).ToListAsync(ct);
        return new StockToReview(query.Days,
        [
            // An archived product is sold out on purpose.
            .. levels.Where(x => !variants.Value[x.Level.VariantId].IsArchived).Select(x =>
            {
                var (level, key) = (x.Level, (x.Level.VariantId, x.Level.LocationId));
                var variant = variants.Value[level.VariantId];
                return new ProductToReview(level.VariantId, level.LocationId, variant.Label, variant.Sku, x.Name, level.OnHand, level.Reserved,
                    Math.Max(0, sold.GetValueOrDefault(key)), first.GetValueOrDefault(key), open.Contains(key));
            }),
        ], ids.Count == PageSize ? ids[^1] : null);
    }
}
