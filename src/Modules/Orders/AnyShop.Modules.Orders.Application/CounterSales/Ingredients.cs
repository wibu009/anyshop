using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.CounterSales;

/// <summary>What the kitchen takes out of the stock for an order (rule 2.15).</summary>
internal static class Ingredients
{
    /// <param name="variants">Locked together with their ingredients.</param>
    public static IReadOnlyList<StockLine> Of(Order order, IReadOnlyDictionary<Guid, VariantInfo> variants) =>
    [
        .. order.Lines.SelectMany(l => variants[l.VariantId].UsedFor(l.Extras.Select(e => e.Id)).Select(i => (i.VariantId, i.UnitCost, Amount: i.Amount * l.Quantity)))
            .GroupBy(i => i.VariantId).Select(g => new StockLine(variants[g.Key], g.Sum(i => i.Amount), g.First().UnitCost, UnitId: null)),
    ];
}
