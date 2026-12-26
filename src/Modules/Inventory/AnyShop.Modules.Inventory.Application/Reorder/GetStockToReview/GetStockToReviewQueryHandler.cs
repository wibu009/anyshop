using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Application.Stock;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Reorder;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Transfers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Reorder.GetStockToReview;

internal sealed class GetStockToReviewQueryHandler(IReadDb db, ICatalog catalog, Batches batches, TimeProvider clock) : IQueryHandler<GetStockToReviewQuery, StockToReview>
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
            .GroupBy(m => new { m.VariantId, m.LocationId }).Select(g => new
            {
                g.Key, First = g.Min(m => m.CreatedAt), Last = g.Where(m => m.Reason == MovementReason.Receipt).Max(m => (DateTimeOffset?)m.CreatedAt),
            })
            .ToDictionaryAsync(g => (g.Key.VariantId, g.Key.LocationId), g => (g.First, g.Last), ct);
        var last = await db.Query<ReorderSuggestion>().Where(s => ids.Contains(s.VariantId) && s.Status != SuggestionStatus.Replaced)
            .GroupBy(s => new { s.VariantId, s.LocationId }).Select(g => g.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id).First())
            .ToDictionaryAsync(s => (s.VariantId, s.LocationId), s => new LastSuggestion(s.Status.ToString(), s.Quantity, s.DecidedAt ?? s.CreatedAt), ct);
        var onItsWay = await db.Query<StockTransfer>().Where(t => t.ClosedAt == null)
            .SelectMany(t => t.Lines, (t, line) => new { t.ToId, line.VariantId, line.Quantity }).Where(l => ids.Contains(l.VariantId))
            .GroupBy(l => new { l.VariantId, l.ToId }).Select(g => new { g.Key, Quantity = g.Sum(l => l.Quantity) })
            .ToDictionaryAsync(g => (g.Key.VariantId, g.Key.ToId), g => g.Quantity, ct);
        var today = await batches.GetTodayAsync(ct);
        var expired = await db.Query<StockBatch>().Where(b => ids.Contains(b.VariantId) && b.ExpiresOn < today).GroupBy(b => new { b.VariantId, b.LocationId })
            .Select(g => new { g.Key, Quantity = g.Sum(b => b.OnHand) }).ToDictionaryAsync(g => (g.Key.VariantId, g.Key.LocationId), g => g.Quantity, ct);
        var levels = await db.Query<StockLevel>().Where(l => ids.Contains(l.VariantId))
            .Join(db.Query<Location>().Where(l => l.Id != Location.InTransitId && l.ClosedAt == null), l => l.LocationId, l => l.Id, (level, location) => new { Level = level, location.Name })
            .OrderBy(x => x.Level.VariantId).ThenBy(x => x.Name).ToListAsync(ct);
        return new StockToReview(query.Days,
        [
            // An archived product is sold out on purpose.
            .. levels.Where(x => !variants.Value[x.Level.VariantId].IsArchived).Select(x =>
            {
                var (level, key) = (x.Level, (x.Level.VariantId, x.Level.LocationId));
                var variant = variants.Value[level.VariantId];
                return new ProductToReview(level.VariantId, level.LocationId, variant.Label, variant.Sku, x.Name, level.OnHand, level.Reserved,
                    Math.Max(0, sold.GetValueOrDefault(key)), first.TryGetValue(key, out var came) ? came.First : null, first.GetValueOrDefault(key).Last, last.GetValueOrDefault(key),
                    onItsWay.GetValueOrDefault(key), variant.Unit, expired.GetValueOrDefault(key));
            }),
        ], ids.Count == PageSize ? ids[^1] : null);
    }
}
