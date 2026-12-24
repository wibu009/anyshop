using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Reports;

/// <summary>
/// What customers got and brought back, on the same days and with the same costs as in the sales report. One line for each
/// order and tax rate.
/// </summary>
internal sealed class SalesBook(IReadDb db, Currency currency) : IBookSource, IOrderNames
{
    public async Task<IReadOnlyList<BookLine>> GetAsync(DateTimeOffset from, DateTimeOffset before, CancellationToken ct)
    {
        var decimals = currency.Decimals;
        var sold = db.Query<Order>().Where(o => o.HandedOverAt >= from && o.HandedOverAt < before);
        var lines = new List<BookLine>();
        foreach (var x in await sold.SelectMany(o => o.Lines, (o, l) => new { o.Id, o.Number, o.Channel, At = o.HandedOverAt!.Value, l.TaxRate, l.LineTotal, l.TaxAmount, Cost = Math.Round(l.UnitCost * l.Quantity, decimals) })
            .GroupBy(x => new { x.Id, x.Number, x.Channel, x.At, x.TaxRate }).Select(g => new { g.Key, Total = g.Sum(x => x.LineTotal), Tax = g.Sum(x => x.TaxAmount), Cost = g.Sum(x => x.Cost) }).ToListAsync(ct))
        {
            lines.Add(new BookLine(Book.Sales, x.Key.At, x.Key.Number, "Sale", x.Key.Channel == OrderChannel.Online ? "Order from the web shop" : "Sale at the counter")
            {
                OrderId = x.Key.Id, Net = x.Total - x.Tax, Tax = x.Tax, TaxRate = x.Key.TaxRate, Cost = x.Cost,
            });
        }

        lines.AddRange((await sold.Where(o => o.DeliveryFee != 0).Select(o => new { o.Id, o.Number, o.HandedOverAt, o.DeliveryFee }).ToListAsync(ct))
            .Select(o => new BookLine(Book.Sales, o.HandedOverAt!.Value, o.Number, "Delivery", "Delivery fee") { OrderId = o.Id, Net = o.DeliveryFee }));
        foreach (var x in await ReturnedGoods.Between(db, db.Query<Return>(), from, before, decimals)
            .GroupBy(x => new { x.ReturnId, x.At, x.OrderId, x.Number, x.WasSold, x.TaxRate }).Select(g => new { g.Key, Amount = g.Sum(x => x.Amount), Tax = g.Sum(x => x.TaxAmount), Cost = g.Sum(x => x.Cost) }).ToListAsync(ct))
        {
            lines.Add(new BookLine(Book.Sales, x.Key.At, x.Key.Number, "Return", x.Key.WasSold ? "Goods came back" : "Broken or lost on the way to the customer")
            {
                OrderId = x.Key.OrderId, Net = x.Tax - x.Amount, Tax = -x.Tax, TaxRate = x.Key.TaxRate, Cost = -x.Cost,
            });
        }

        return lines;
    }

    public Task<IReadOnlyList<BookLine>> GetOpeningAsync(DateTimeOffset before, CancellationToken ct) => Task.FromResult<IReadOnlyList<BookLine>>([]);

    public async Task<IReadOnlyDictionary<Guid, OrderName>> FindOrdersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Query<Order>().Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => new OrderName(o.Id, o.Number), ct);

    public async Task<IReadOnlyDictionary<Guid, OrderName>> FindReturnsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        (await db.Query<Return>().Where(r => ids.Contains(r.Id)).Join(db.Query<Order>(), r => r.OrderId, o => o.Id, (r, o) => new { r.Id, OrderId = o.Id, o.Number }).ToListAsync(ct))
            .ToDictionary(x => x.Id, x => new OrderName(x.OrderId, x.Number));
}
