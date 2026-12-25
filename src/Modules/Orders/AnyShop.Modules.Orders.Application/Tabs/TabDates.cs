using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Tabs;

/// <summary>Guests can always pay for what they had (rule 5.22), so nobody may bring them something that has expired.</summary>
internal static class TabDates
{
    /// <returns>What is wrong, or null.</returns>
    public static async Task<Error?> CheckAsync(IAvailability availability, IReadOnlyCollection<PricedItem> items, IReadOnlyDictionary<Guid, VariantInfo> variants, Guid locationId, CancellationToken ct)
    {
        var dated = items.Where(i => variants[i.VariantId].HasBatches).GroupBy(i => i.VariantId).ToList();
        if (dated.Count == 0)
        {
            return null;
        }

        var left = await availability.GetAsync(dated.ConvertAll(g => g.Key), ct, locationId);
        return dated.Find(g => left.GetValueOrDefault(g.Key) < g.Sum(i => i.Quantity)) is { } missing ? OrderErrors.NotEnough(variants[missing.Key].Label, left.GetValueOrDefault(missing.Key)) : null;
    }
}
