using AnyShop.Common.Application.Data;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Reports;

/// <summary>What customers got and brought back, on the same days as in the sales report. One line for each order and tax rate.</summary>
internal sealed class SalesBook(IReadDb db) : IBookSource, IOrderNames
{
    public async Task<IReadOnlyList<BookLine>> GetAsync(DateTimeOffset from, DateTimeOffset before, CancellationToken ct)
    {
        var sold = db.Query<Order>().Where(o => o.HandedOverAt >= from && o.HandedOverAt < before);
        var lines = new List<BookLine>();
        foreach (var x in await sold.SelectMany(o => o.Lines, (o, l) => new { o.Id, o.Number, o.Channel, At = o.HandedOverAt!.Value, l.TaxRate, l.LineTotal, l.TaxAmount })
            .GroupBy(x => new { x.Id, x.Number, x.Channel, x.At, x.TaxRate }).Select(g => new { g.Key, Total = g.Sum(x => x.LineTotal), Tax = g.Sum(x => x.TaxAmount) }).ToListAsync(ct))
        {
            lines.Add(new BookLine(Book.Sales, x.Key.At, x.Key.Number, "Sale", x.Key.Channel == OrderChannel.Online ? "Order from the web shop" : "Sale at the counter")
            {
                OrderId = x.Key.Id, Net = x.Total - x.Tax, Tax = x.Tax, TaxRate = x.Key.TaxRate,
            });
        }

        lines.AddRange((await sold.Where(o => o.DeliveryFee != 0).Select(o => new { o.Id, o.Number, o.HandedOverAt, o.DeliveryFee }).ToListAsync(ct))
            .Select(o => new BookLine(Book.Sales, o.HandedOverAt!.Value, o.Number, "Delivery", "Delivery fee") { OrderId = o.Id, Net = o.DeliveryFee }));
        foreach (var x in await db.Query<Return>().Where(r => r.CreatedAt >= from && r.CreatedAt < before)
            .Join(db.Query<Order>().Where(o => o.HandedOverAt != null), r => r.OrderId, o => o.Id, (r, o) => new { r.Id, r.CreatedAt, r.Lines, r.OrderId, o.Number })
            .SelectMany(r => r.Lines, (r, l) => new { r.Id, r.CreatedAt, r.OrderId, r.Number, l.OrderLineId, l.Amount, l.TaxAmount })
            .Join(db.Query<OrderLine>(), x => x.OrderLineId, l => l.Id, (x, l) => new { x.Id, x.CreatedAt, x.OrderId, x.Number, x.Amount, x.TaxAmount, l.TaxRate })
            .GroupBy(x => new { x.Id, x.CreatedAt, x.OrderId, x.Number, x.TaxRate }).Select(g => new { g.Key, Amount = g.Sum(x => x.Amount), Tax = g.Sum(x => x.TaxAmount) }).ToListAsync(ct))
        {
            lines.Add(new BookLine(Book.Sales, x.Key.CreatedAt, x.Key.Number, "Return", "Goods came back") { OrderId = x.Key.OrderId, Net = x.Tax - x.Amount, Tax = -x.Tax, TaxRate = x.Key.TaxRate });
        }

        return lines;
    }

    public Task<IReadOnlyList<BookLine>> GetOpeningAsync(DateTimeOffset before, CancellationToken ct) => Task.FromResult<IReadOnlyList<BookLine>>([]);

    public async Task<IReadOnlyDictionary<Guid, OrderName>> FindAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var names = await db.Query<Order>().Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => new OrderName(o.Id, o.Number), ct);
        foreach (var x in await db.Query<Return>().Where(r => ids.Contains(r.Id)).Join(db.Query<Order>(), r => r.OrderId, o => o.Id, (r, o) => new { r.Id, OrderId = o.Id, o.Number }).ToListAsync(ct))
        {
            // Both halves of an exchange have the same ID. The return is about the older order, and the sale has its own.
            names.TryAdd(x.Id, new OrderName(x.OrderId, x.Number));
        }

        return names;
    }
}
