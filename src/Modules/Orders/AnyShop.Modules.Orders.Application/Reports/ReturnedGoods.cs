using AnyShop.Common.Application.Data;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;

namespace AnyShop.Modules.Orders.Application.Reports;

internal sealed class ReturnedLine
{
    public Guid ReturnId { get; init; }
    public DateTimeOffset At { get; init; }
    public Guid OrderId { get; init; }
    public required string Number { get; init; }
    public bool WasSold { get; init; }
    public Guid VariantId { get; init; }
    public decimal TaxRate { get; init; }
    public decimal Quantity { get; init; }
    public decimal Amount { get; init; }
    public decimal TaxAmount { get; init; }

    /// <summary>What the goods cost when they were sold, if they can be sold again. Negative if a delivery broke or lost them.</summary>
    public decimal Cost { get; init; }
}

/// <summary>What came back, line by line. The sales report and the books both use it, so they always have the same amounts.</summary>
internal static class ReturnedGoods
{
    public static IQueryable<ReturnedLine> Between(IReadDb db, IQueryable<Return> returns, DateTimeOffset from, DateTimeOffset before, int decimals)
    {
        var earlier = db.Query<Return>().SelectMany(r => r.Lines, (r, l) => new { At = r.CreatedAt, l.OrderLineId, l.Quantity });
        return returns.Where(r => r.CreatedAt >= from && r.CreatedAt < before)
            .Join(db.Query<Order>(), r => r.OrderId, o => o.Id, (r, o) => new { r.Id, r.CreatedAt, r.Lines, OrderId = o.Id, o.Number, WasSold = o.HandedOverAt != null })
            .SelectMany(r => r.Lines, (r, l) => new { r.Id, At = r.CreatedAt, r.OrderId, r.Number, r.WasSold, Line = l })
            .Join(db.Query<OrderLine>(), x => x.Line.OrderLineId, l => l.Id, (x, l) => new
            {
                x.Id, x.At, x.OrderId, x.Number, x.WasSold, x.Line, l.VariantId, l.TaxRate, Whole = l.Quantity, Total = Math.Round(l.UnitCost * l.Quantity, decimals),
                Before = earlier.Where(e => e.OrderLineId == l.Id && e.At < x.At).Sum(e => e.Quantity),
            })
            // The cost is divided like the price (rule 1.6), so the parts of a line never add up to more or less than the line.
            .Select(x => new
            {
                x.Id, x.At, x.OrderId, x.Number, x.WasSold, x.Line, x.VariantId, x.TaxRate, IsBack = x.Line.Condition == ReturnCondition.Resellable,
                Part = Math.Round(x.Total * (x.Before + x.Line.Quantity) / x.Whole, decimals) - Math.Round(x.Total * x.Before / x.Whole, decimals),
            })
            // Nobody bought the goods of a failed delivery. They only cost the shop something if they broke or got lost on the way.
            .Where(x => x.WasSold || !x.IsBack)
            .Select(x => new ReturnedLine
            {
                ReturnId = x.Id, At = x.At, OrderId = x.OrderId, Number = x.Number, WasSold = x.WasSold, VariantId = x.VariantId, TaxRate = x.TaxRate,
                Amount = x.WasSold ? x.Line.Amount : 0, TaxAmount = x.WasSold ? x.Line.TaxAmount : 0, Quantity = x.WasSold ? x.Line.Quantity : 0,
                // Broken and lost goods are not in stock again, so their cost stays with the shop.
                Cost = !x.WasSold ? -x.Part : x.IsBack ? x.Part : 0,
            });
    }
}
