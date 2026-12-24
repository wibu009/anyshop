using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Reports.GetStockReport;

internal sealed class GetStockReportQueryHandler(IReadDb db, ICatalog catalog, Currency currency, ICurrentAccess currentAccess)
    : IQueryHandler<GetStockReportQuery, StockReport>
{
    public async Task<Result<StockReport>> HandleAsync(GetStockReportQuery query, CancellationToken ct)
    {
        var access = currentAccess.Get();
        var (locationIds, seesCosts) = (access.LocationIds, access.Has(Permission.ViewCosts));
        var levels = await db.Query<StockLevel>()
            .Where(l => (query.LocationId == null || l.LocationId == query.LocationId) && (locationIds == null || locationIds.Contains(l.LocationId)))
            .GroupBy(l => l.VariantId).Select(g => new { VariantId = g.Key, OnHand = g.Sum(l => l.OnHand), Reserved = g.Sum(l => l.Reserved) })
            .Where(l => l.OnHand != 0 || l.Reserved != 0).ToListAsync(ct);
        var pieces = await db.Query<StockUnit>().Where(u => u.Status == UnitStatus.InStock || u.Status == UnitStatus.Reserved)
            .Where(u => (query.LocationId == null || u.LocationId == query.LocationId) && (locationIds == null || locationIds.Contains(u.LocationId)))
            .GroupBy(u => u.VariantId).Select(g => new { g.Key, Cost = g.Sum(u => u.UnitCost) }).ToDictionaryAsync(g => g.Key, g => g.Cost, ct);
        var moves = await db.Query<StockMovement>()
            .Where(m => (query.LocationId == null || m.LocationId == query.LocationId) && (locationIds == null || locationIds.Contains(m.LocationId)))
            .GroupBy(m => m.VariantId).Select(g => new
            {
                g.Key, First = g.Min(m => m.CreatedAt), LastReceived = g.Where(m => m.Reason == MovementReason.Receipt).Max(m => (DateTimeOffset?)m.CreatedAt),
            }).ToDictionaryAsync(g => g.Key, ct);
        var variants = await catalog.GetVariantsAsync([.. levels.Select(l => l.VariantId)], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var products = levels.ConvertAll(l =>
        {
            var (variant, moved) = (variants.Value[l.VariantId], moves.GetValueOrDefault(l.VariantId));
            var value = currency.Round(variant.HasSerials ? pieces.GetValueOrDefault(l.VariantId) : l.OnHand * variant.AverageCost);
            return new StockOfProduct(l.VariantId, variant.Label, variant.Sku, l.OnHand, l.Reserved, seesCosts ? value : null, moved?.LastReceived ?? moved?.First);
        });
        return new StockReport(seesCosts ? products.Sum(p => p.Value) : null, [.. products.OrderByDescending(p => p.Value).ThenBy(p => p.Name).ThenBy(p => p.Sku)]);
    }
}
