using System.Collections.ObjectModel;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Prices;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Prices;

internal sealed class PriceList(IReadDb db, SalePrices sales, Currency currency) : IPriceList
{
    public async Task<IReadOnlyDictionary<Guid, decimal>> GetAsync(IReadOnlyCollection<PricedQuantity> lines, PricePlace place, CancellationToken ct, DateTimeOffset? at = null)
    {
        var (ids, groupId) = (lines.Select(l => l.VariantId).Distinct().ToList(), place.Group?.Id);
        var special = (await db.Query<SpecialPrice>().Where(p => ids.Contains(p.VariantId) && (p.LocationId == null || p.LocationId == place.LocationId) && (p.GroupId == null || p.GroupId == groupId))
            .ToListAsync(ct)).ToLookup(p => p.VariantId);
        var sale = await sales.LoadAsync(ct, at);
        // Ten shirts are ten shirts, whatever their size.
        var quantities = lines.GroupBy(l => l.ProductId).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
        return lines.DistinctBy(l => l.VariantId).ToDictionary(l => l.VariantId, l =>
        {
            var normal = special[l.VariantId].FirstOrDefault(p => p.LocationId is not null)?.Price ?? l.NormalPrice;
            var during = place.LocationId is null ? sale.InWebShop(normal, l.Kind, l.ProductId) : sale.AtCounter(normal, l.Kind, l.ProductId);
            var fitting = special[l.VariantId].Where(p => p.LocationId is null && p.FromQuantity <= quantities[l.ProductId]).ToList();
            var forGroup = place.Group is { Percent: > 0 } group && !fitting.Exists(p => p.GroupId is not null)
                ? Math.Max(currency.Round(normal * (100 - group.Percent) / 100), Math.Min(normal, currency.SmallestUnit)) : normal;
            return fitting.Select(p => p.Price).Append(during).Append(forGroup).Min();
        });
    }
}
