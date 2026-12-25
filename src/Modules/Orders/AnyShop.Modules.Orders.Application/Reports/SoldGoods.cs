using AnyShop.Common.Application.Data;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Reports;

/// <summary>What is on an invoice. It has the same amounts as the books.</summary>
internal sealed class SoldGoods(IReadDb db) : ISoldGoods
{
    public async Task<SoldOrder?> FindOrderAsync(Guid orderId, CancellationToken ct)
    {
        if (await db.Query<Order>().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == orderId, ct) is not { } order)
        {
            return null;
        }

        var returns = await db.Query<Return>().Include(r => r.Lines).Where(r => r.OrderId == orderId).ToListAsync(ct);
        var back = returns.SelectMany(r => r.Lines).ToLookup(l => l.OrderLineId);
        var lines = order.Lines.OrderBy(l => l.Position).Select(l =>
        {
            var tax = l.TaxAmount - back[l.Id].Sum(b => b.TaxAmount);
            return new SoldLine(NameOf(l), l.Sku, l.Quantity - back[l.Id].Sum(b => b.Quantity), l.LineTotal - back[l.Id].Sum(b => b.Amount) - tax, l.TaxRate, tax, l.Unit);
        }).Where(l => l.Quantity > 0).ToList();
        if (order.DeliveryFee > 0)
        {
            // Without tax, as in the books.
            lines.Add(new SoldLine("Delivery", Sku: null, 1, order.DeliveryFee, 0, 0));
        }

        return new SoldOrder(order.Id, order.Number, order.LocationId, order.HandedOverAt, lines, [.. returns.Select(r => r.Id)]);
    }

    public async Task<SoldOrder?> FindReturnAsync(Guid returnId, CancellationToken ct)
    {
        if (await db.Query<Return>().Include(r => r.Lines).SingleOrDefaultAsync(r => r.Id == returnId, ct) is not { } back)
        {
            return null;
        }

        var order = await db.Query<Order>().Include(o => o.Lines).SingleAsync(o => o.Id == back.OrderId, ct);
        var sold = order.Lines.ToDictionary(l => l.Id);
        return new SoldOrder(order.Id, order.Number, order.LocationId, order.HandedOverAt, [.. back.Lines.Select(b => (Back: b, Line: sold[b.OrderLineId])).OrderBy(x => x.Line.Position)
            .Select(x => new SoldLine(NameOf(x.Line), x.Line.Sku, x.Back.Quantity, x.Back.Amount - x.Back.TaxAmount, x.Line.TaxRate, x.Back.TaxAmount, x.Line.Unit))], [returnId]);
    }

    private static string NameOf(OrderLine line) => line.Options.Length == 0 ? line.ProductName : $"{line.ProductName} ({line.Options})";
}
