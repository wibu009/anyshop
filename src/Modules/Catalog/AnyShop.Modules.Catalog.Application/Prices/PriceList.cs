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
        var (ids, groupId) = (lines.Select(l => l.Variant.Id).Distinct().ToList(), place.Group?.Id);
        var special = (await db.Query<SpecialPrice>().Where(p => ids.Contains(p.VariantId) && (p.LocationId == null || p.LocationId == place.LocationId) && (p.GroupId == null || p.GroupId == groupId))
            .ToListAsync(ct)).ToLookup(p => p.VariantId);
        var sale = await sales.LoadAsync(ct, at);
        // Ten shirts are ten shirts, whatever their size.
        var quantities = lines.GroupBy(l => l.Variant.ProductId).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
        return lines.Select(l => l.Variant).DistinctBy(v => v.Id).ToDictionary(v => v.Id, v =>
        {
            var normal = special[v.Id].FirstOrDefault(p => p.LocationId is not null)?.Price ?? v.Price;
            var during = place.LocationId is null ? sale.InWebShop(normal, v.Kind, v.ProductId) : sale.AtCounter(normal, v.Kind, v.ProductId);
            var others = special[v.Id].Where(p => p.LocationId is null).ToList();
            var forGroup = place.Group is { Percent: > 0 } group && !others.Exists(p => p.GroupId is not null)
                ? Math.Max(currency.Round(normal * (100 - group.Percent) / 100), Math.Min(normal, currency.SmallestUnit)) : normal;
            return others.Where(p => p.FromQuantity <= quantities[v.ProductId]).Select(p => p.Price).Append(during).Append(forGroup).Min();
        });
    }
}
