using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.CounterSales;

/// <summary>What the lines of an order take out of the stock.</summary>
internal static class Ingredients
{
    /// <summary>Everything that has to be locked before the goods of the order leave.</summary>
    public static IReadOnlyCollection<Guid> ToLock(Order order) =>
        [.. order.Lines.Select(l => l.VariantId).Concat(order.Lines.SelectMany(l => l.Ingredients).Select(i => i.VariantId)).Distinct()];

    /// <summary>The goods of a line, or the parts of a bundle (rule 2.17).</summary>
    public static IEnumerable<StockLine> GoodsOf(OrderLine line, decimal quantity, IReadOnlyDictionary<Guid, VariantInfo> variants) => line.GetParts().Any()
        ? line.GetParts().Select(p => new StockLine(variants[p.VariantId], p.Amount * quantity, p.UnitCost))
        : [new StockLine(variants[line.VariantId], quantity, line.UnitCost, line.UnitId)];

    /// <param name="goneSince">Then somebody else has them already.</param>
    public static IReadOnlyCollection<StockLine> GoodsOf(Order order, IReadOnlyDictionary<Guid, VariantInfo> variants, DateTimeOffset? goneSince = null) =>
        [.. order.Lines.SelectMany(l => GoodsOf(l, l.Quantity, variants)).Select(l => l with { GoneSince = goneSince })];

    /// <summary>What the kitchen uses (rule 2.15).</summary>
    /// <param name="variants">Locked together with their ingredients.</param>
    public static IReadOnlyList<StockLine> Of(Order order, IReadOnlyDictionary<Guid, VariantInfo> variants) =>
    [
        .. order.Lines.SelectMany(l => l.Ingredients.Where(i => i.Part is null).Select(i => (i.VariantId, i.UnitCost, Amount: i.Amount * l.Quantity)))
            .GroupBy(i => i.VariantId).Select(g => new StockLine(variants[g.Key], g.Sum(i => i.Amount), g.First().UnitCost, UnitId: null)),
    ];
}
