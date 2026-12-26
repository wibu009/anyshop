using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Offline;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Orders.Domain.Tabs;
using AnyShop.Modules.Orders.Domain.Rules;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

internal sealed class GetOrderQueryHandler(IReadDb db, OnlineOrderReader online, IPayments payments, ITransferRefunds refunds, IActorNames actorNames, ICurrentAccess currentAccess, Currency currency)
    : IQueryHandler<GetOrderQuery, OrderResponse>
{
    public async Task<Result<OrderResponse>> HandleAsync(GetOrderQuery query, CancellationToken ct)
    {
        var order = await db.Query<Order>().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == query.Id, ct);
        var access = currentAccess.Get();
        if (order is null || !access.CanUse(order.LocationId))
        {
            return OrderErrors.NotFound;
        }

        var returns = await db.Query<Return>().Include(r => r.Lines)
            .Where(r => r.OrderId == order.Id).OrderBy(r => r.CreatedAt).ToListAsync(ct);
        var money = await payments.GetMoneyAsync(order.Id, ct);
        var requests = await refunds.GetAsync(order.Id, ct);
        var names = await actorNames.LoadAsync(
            [order.Actor, .. requests.Select(r => r.RequestedBy), .. requests.Select(r => r.DecidedBy).OfType<Actor>(), .. returns.Select(r => r.Actor), .. money.Payments.Select(p => p.Actor), .. money.Refunds.Select(r => r.Actor)], ct);
        var returned = returns.SelectMany(r => r.Lines).ToLookup(l => l.OrderLineId, l => l.Quantity);
        var returnIds = returns.ConvertAll(r => (Guid?)r.Id);
        var exchangedFor = returns.Count == 0 ? [] : await db.Query<Order>().Where(o => returnIds.Contains(o.ExchangeReturnId))
            .ToDictionaryAsync(o => o.ExchangeReturnId!.Value, o => new OrderLink(o.Id, o.Number), ct);
        var exchangedFrom = order.ExchangeReturnId is null ? null : await db.Query<Return>().Where(r => r.Id == order.ExchangeReturnId)
            .Join(db.Query<Order>(), r => r.OrderId, o => o.Id, (_, o) => new OrderLink(o.Id, o.Number)).SingleAsync(ct);

        var seesCosts = access.Has(Permission.ViewCosts);
        // Customers of the web shop write phone numbers and door codes into it. At the counter, the staff wrote it themselves.
        var seesNotes = order.Channel == OrderChannel.Counter || access.Has(Permission.ViewContacts) || access.Has(Permission.ManageOnlineOrders);
        // Banks write the full name of the customer into it.
        var seesReferences = access.Has(Permission.ViewContacts) || access.Has(Permission.ConfirmPayments);
        // Whoever approves a refund must see where the money goes.
        var seesAccounts = seesReferences || access.Has(Permission.ApproveRefunds);
        return new OrderResponse(order.Id, order.Number, order.Channel.ToString(), order.LocationId,
            order.Status.ToString(), order.PaymentStatus.ToString(), order.FulfillmentStatus.ToString(), order.Currency,
            order.Lines.Sum(l => currency.Round(l.UnitPrice * l.Quantity)), order.Lines.Sum(l => l.Discount + l.OrderDiscount),
            order.DiscountReason, order.PricesIncludeTax, order.Lines.Sum(l => l.TaxAmount), order.Total, order.ReturnableUntil,
            exchangedFrom, order.CreatedAt, names[order.Actor],
            [.. order.Lines.OrderBy(l => l.Position).Select(l => new OrderLineResponse(
                l.Id, l.VariantId, l.ProductName, l.Options, l.Sku, l.Serial, l.Quantity, l.UnitPrice, l.Discount, l.OrderDiscount,
                l.TaxRate, l.TaxAmount, l.LineTotal, seesCosts ? l.UnitCost : null,
                seesCosts ? l.LineTotal - l.TaxAmount - currency.Round(l.UnitCost * l.Quantity) : null,
                returned[l.Id].Sum(), l.Quantity - returned[l.Id].Sum(), seesNotes ? order.NoteOf(l) : null, l.Unit,
                [.. l.GetParts().Select(p => new LinePart(p.Part!, p.Amount))], l.WarrantyMonths))],
            [.. money.Payments.Select(p => new PaymentResponse(
                p.Id, p.Method, p.Amount, p.CashReceived, p.CashReceived - p.Amount, seesReferences ? p.Reference : null, p.CreatedAt, names[p.Actor]))],
            [.. money.Refunds.Select(r => new RefundResponse(r.Id, r.ReturnId, r.Method, r.Amount, r.CreatedAt, names[r.Actor]))],
            [.. returns.Select(r => new ReturnResponse(r.Id, r.LocationId, r.Amount, exchangedFor.GetValueOrDefault(r.Id), r.CreatedAt, names[r.Actor],
                [.. r.Lines.Select(l => new ReturnLineResponse(l.OrderLineId, l.Quantity, l.Condition.ToString(), l.Amount))]))],
            await online.ReadAsync(order, ct), await FindOriginAsync(order.Id, ct),
            await db.Query<OrderRule>().Where(r => r.OrderId == order.Id).OrderBy(r => r.Position).Select(r => new RuleResponse(r.Key, r.Name, r.Action.ToString(), r.Amount, r.Text, r.Code)).ToListAsync(ct),
            order.Owed,
            [.. requests.Select(r => new RefundRequestResponse(r.Id, r.Amount, seesAccounts ? r.Destination : null, r.Status, r.RequestedAt,
                names[r.RequestedBy], r.DecidedAt, r.DecidedBy is null ? null : names[r.DecidedBy]))],
            order.CustomerId is null ? null : await db.Query<Customer>().Where(c => c.Id == order.CustomerId).Select(c => new OrderCustomer(c.Id, c.Name)).SingleAsync(ct), order.Due,
            order.TabId is null ? null : await db.Query<Tab>().Where(t => t.Id == order.TabId).Select(t => t.Name).SingleAsync(ct), await ReadPointsAsync(order, ct));
    }

    private async Task<OrderPoints?> ReadPointsAsync(Order order, CancellationToken ct)
    {
        var moves = order.CustomerId is null ? [] : await db.Query<PointMove>().Where(m => m.OrderId == order.Id).Select(m => new { m.Kind, m.Points }).ToListAsync(ct);
        return moves.Count == 0 ? null : new OrderPoints(order.PointsSpent, order.PointsDiscount, moves.Where(m => m.Kind is PointMoveKind.Earned or PointMoveKind.TakenBack).Sum(m => m.Points),
            await db.Query<PointMove>().Where(m => m.CustomerId == order.CustomerId).SumAsync(m => m.Points, ct));
    }

    private async Task<OfflineOrigin?> FindOriginAsync(Guid orderId, CancellationToken ct)
    {
        if (await db.Query<OfflineSale>().Where(s => s.Id == orderId).Join(db.Query<OfflineTill>(), s => s.TillId, t => t.Id, (sale, till) => new { Sale = sale, till.Name })
            .SingleOrDefaultAsync(ct) is not { } origin)
        {
            return null;
        }

        var seller = origin.Sale.Seller;
        return new OfflineOrigin(origin.Name, (await actorNames.LoadAsync([seller], ct))[seller], origin.Sale.ReceivedAt);
    }
}
