using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Customers;

/// <summary>Points that a customer earns and spends (rule 7.10).</summary>
internal sealed class PointsDesk(IReadDb db, ICustomerRepository customers, ISettings settings, ICurrentActor actor, Currency currency, TimeProvider clock)
{
    public Task<long> GetBalanceAsync(Guid customerId, CancellationToken ct) => db.Query<PointMove>().Where(m => m.CustomerId == customerId).SumAsync(m => m.Points, ct);

    /// <summary>What these points take off a sale. For a real sale, the customer must be locked, so nobody spends the same points twice.</summary>
    public async Task<Result<decimal>> GetWorthAsync(Guid? customerId, long points, CancellationToken ct)
    {
        if (points == 0)
        {
            return 0;
        }

        if (customerId is not { } id)
        {
            return CustomerErrors.PointsNeedCustomer;
        }

        var worth = await settings.GetAsync(OrderSettings.PointWorth, ct);
        if (worth == 0)
        {
            return CustomerErrors.PointsOff;
        }

        var left = await GetBalanceAsync(id, ct);
        return points <= left ? currency.Round(points * worth) : CustomerErrors.TooFewPoints(Math.Max(0, left));
    }

    /// <summary>What somebody earns with a sale of this amount. Points for a part of an amount are left out.</summary>
    public async Task<long> GetEarnedAsync(decimal total, CancellationToken ct) =>
        await settings.GetAsync(OrderSettings.AmountForPoint, ct) is > 0 and var amount ? (long)Math.Floor(total / amount) : 0;

    /// <summary>After a sale is saved.</summary>
    public async Task RecordSaleAsync(Order order, CancellationToken ct)
    {
        if (order.CustomerId is not { } customerId)
        {
            return;
        }

        Add(order, customerId, PointMoveKind.Spent, -order.PointsSpent, returnId: null);
        Add(order, customerId, PointMoveKind.Earned, await GetEarnedAsync(order.Total, ct), returnId: null);
    }

    /// <summary>
    /// After a return is saved, under the lock of the order. The customer keeps the points of what they keep. They can have less
    /// than nothing afterwards, or somebody could earn points, spend them, and bring the goods back.
    /// </summary>
    public async Task RecordReturnAsync(Order order, Guid returnId, CancellationToken ct)
    {
        if (order.CustomerId is not { } customerId)
        {
            return;
        }

        var moves = await db.Query<PointMove>().Where(m => m.OrderId == order.Id).GroupBy(m => m.Kind).Select(g => new { g.Key, Points = g.Sum(m => m.Points) }).ToDictionaryAsync(g => g.Key, g => g.Points, ct);
        if (moves.Count == 0)
        {
            return;
        }

        var returned = await db.Query<Return>().Where(r => r.OrderId == order.Id).SelectMany(r => r.Lines).ToListAsync(ct);
        var earned = moves.GetValueOrDefault(PointMoveKind.Earned);
        if (earned > 0)
        {
            var kept = (long)Math.Floor(earned * (order.Total - returned.Sum(l => l.Amount)) / order.Total);
            Add(order, customerId, PointMoveKind.TakenBack, kept - earned - moves.GetValueOrDefault(PointMoveKind.TakenBack), returnId);
        }

        var spent = -moves.GetValueOrDefault(PointMoveKind.Spent);
        if (spent > 0)
        {
            // The same way in which the points were spread over the lines: by their prices after all other discounts.
            var pieces = returned.ToLookup(l => l.OrderLineId, l => l.Quantity);
            var weights = order.Lines.Select(l => (Weight: currency.Round(l.UnitPrice * l.Quantity) - l.Discount, l.Quantity, Back: pieces[l.Id].Sum())).ToList();
            var (back, all) = (weights.Sum(w => w.Weight * w.Back / w.Quantity), weights.Sum(w => w.Weight));
            Add(order, customerId, PointMoveKind.GivenBack, (long)Math.Floor(spent * back / all) - moves.GetValueOrDefault(PointMoveKind.GivenBack), returnId);
        }
    }

    private void Add(Order order, Guid customerId, PointMoveKind kind, long points, Guid? returnId)
    {
        if (points != 0)
        {
            customers.Add(PointMove.ForOrder(customerId, kind, points, order.Id, returnId, actor.Get(), clock.GetUtcNow()));
        }
    }
}
