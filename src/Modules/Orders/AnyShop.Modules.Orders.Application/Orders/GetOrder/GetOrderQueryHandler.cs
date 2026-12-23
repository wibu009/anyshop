using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

internal sealed class GetOrderQueryHandler(IReadDb db, IPayments payments, IActorNames actorNames, Currency currency)
    : IQueryHandler<GetOrderQuery, OrderResponse>
{
    public async Task<Result<OrderResponse>> HandleAsync(GetOrderQuery query, CancellationToken ct)
    {
        var order = await db.Query<Order>().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == query.Id, ct);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        var returns = await db.Query<Return>().Include(r => r.Lines)
            .Where(r => r.OrderId == order.Id).OrderBy(r => r.CreatedAt).ToListAsync(ct);
        var money = await payments.GetMoneyAsync(order.Id, ct);
        var names = await actorNames.LoadAsync(
            [order.Actor, .. returns.Select(r => r.Actor), .. money.Payments.Select(p => p.Actor), .. money.Refunds.Select(r => r.Actor)], ct);
        var returned = returns.SelectMany(r => r.Lines).ToLookup(l => l.OrderLineId, l => l.Quantity);

        return new OrderResponse(order.Id, order.Number, order.Channel.ToString(), order.LocationId,
            order.Status.ToString(), order.PaymentStatus.ToString(), order.FulfillmentStatus.ToString(),
            order.Currency, order.Total, order.CreatedAt, names[order.Actor],
            [.. order.Lines.OrderBy(l => l.Position).Select(l => new OrderLineResponse(
                l.Id, l.VariantId, l.ProductName, l.Sku, l.Quantity, l.UnitPrice, l.LineTotal,
                l.UnitCost, l.LineTotal - currency.Round(l.UnitCost * l.Quantity), returned[l.Id].Sum()))],
            [.. money.Payments.Select(p => new PaymentResponse(p.Id, p.Method, p.Amount, p.CreatedAt, names[p.Actor]))],
            [.. money.Refunds.Select(r => new RefundResponse(r.Id, r.ReturnId, r.Method, r.Amount, r.CreatedAt, names[r.Actor]))],
            [.. returns.Select(r => new ReturnResponse(r.Id, r.LocationId, r.CreatedAt, names[r.Actor],
                [.. r.Lines.Select(l => new ReturnLineResponse(l.OrderLineId, l.Quantity, l.Condition.ToString()))]))]);
    }
}
