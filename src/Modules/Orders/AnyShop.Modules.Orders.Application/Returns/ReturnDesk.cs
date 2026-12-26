using AnyShop.Modules.Orders.Domain.Repairs;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Offline;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Returns;

/// <summary>The steps that a return and an exchange have in common.</summary>
internal sealed class ReturnDesk(
    IReturnRepository returns, IRepairRepository repairs, PointsDesk points, IOfflineRepository offline, ICatalog catalog, IInventory inventory, IPayments payments, IAuditLog audit, ICurrentAccess access,
    IReadDb db, IUnitOfWork unitOfWork, ICurrentActor currentActor, Currency currency,
    TimeProvider clock)
{
    /// <summary>
    /// What the customer gets for the goods. Never more than what is left of their payment: at a till without a connection,
    /// they may have paid less than the goods cost.
    /// </summary>
    public async Task<decimal> GetRefundAsync(Order order, Return goodsReturn, CancellationToken ct)
    {
        if (order.Channel != OrderChannel.Counter)
        {
            return goodsReturn.Amount;
        }

        var balance = await payments.GetBalanceAsync(order.Id, ct);
        var most = Math.Min(goodsReturn.Amount, balance.Paid - balance.Refunded);
        if (order.Due == 0)
        {
            return most;
        }

        // What comes back first makes the debt smaller. Only what the customer paid beyond the goods they keep is money for them.
        var before = await db.Query<Return>().Where(r => r.OrderId == order.Id && r.Id != goodsReturn.Id).SelectMany(r => r.Lines).SumAsync(l => l.Amount, ct);
        return Math.Clamp(balance.Paid - balance.Refunded - (order.Total - before - goodsReturn.Amount), 0, most);
    }

    /// <summary>Calculates a return without saving it.</summary>
    public async Task<Result<Return>> PrepareAsync(
        Order order, Guid returnId, IReadOnlyList<ReturnedItem> items, bool allowLate, string fingerprint, CancellationToken ct, Guid? locationId = null)
    {
        // Nobody sells a coffee a second time. Its ingredients are gone, so their cost stays with the shop (rule 2.15).
        var made = (await catalog.GetWithoutStockAsync([.. order.Lines.Select(l => l.VariantId).Distinct()], ct)).ToHashSet();
        var used = order.Lines.Where(l => made.Contains(l.VariantId)).Select(l => l.Id).ToHashSet();
        items = [.. items.Select(i => used.Contains(i.OrderLineId) && i.Condition == ReturnCondition.Resellable ? i with { Condition = ReturnCondition.Damaged } : i)
            .GroupBy(i => (i.OrderLineId, i.Condition)).Select(g => g.First() with { Quantity = g.Sum(i => i.Quantity) })];
        return order.TakeBack(returnId, items, await returns.GetReturnedQuantitiesAsync(order.Id, ct), allowLate, currency, currentActor.Get(),
            fingerprint, clock.GetUtcNow(), locationId);
    }

    /// <summary>Saves the return and puts resellable goods back into stock. The order must be locked.</summary>
    /// <param name="locationId">Where the goods are now, if it is not where they were sold.</param>
    /// <param name="alsoLock">Variants that the caller needs later. All are locked at once, in a fixed order (rule 3.5).</param>
    public async Task<Result<Return>> TakeBackAsync(
        Order order, Guid returnId, IReadOnlyList<ReturnedItem> items, bool allowLate, string fingerprint, IEnumerable<Guid> alsoLock,
        CancellationToken ct, Guid? locationId = null)
    {
        var place = await inventory.CheckLocationAsync(locationId ?? order.LocationId, ct);
        if (!place.IsSuccess)
        {
            return place.Error;
        }

        var prepared = await PrepareAsync(order, returnId, items, allowLate, fingerprint, ct, locationId);
        if (!prepared.IsSuccess)
        {
            return prepared;
        }

        // Otherwise an invented sale could be turned into cash before anybody has looked at it.
        if (!access.Get().Has(Permission.ReviewOfflineSales) && await offline.FindSaleAsync(order.Id, ct) is { NeedsReview: true })
        {
            return OfflineErrors.NotLookedAt;
        }

        var goodsReturn = prepared.Value;
        if (goodsReturn.CreatedAt > order.ReturnableUntil)
        {
            if (!goodsReturn.Actor.IsHuman || !access.Get().Has(Permission.AllowLateReturns))
            {
                return OrderErrors.LateReturnNotAllowed;
            }

            audit.Record(new AuditEvent("return.late", "Order", order.Id.ToString(), $"Took goods of order {order.Number} back after the time to return them")
            {
                After = new { order.ReturnableUntil, goodsReturn.Amount },
            });
        }

        // The customer cannot give back what the shop has for a repair. Of two equal lamps, the other one can come back.
        var here = await repairs.CountOpenAsync([.. goodsReturn.Lines.Select(l => l.OrderLineId).Distinct()], ct);
        if (here.Count > 0)
        {
            var cameBack = await returns.GetReturnedQuantitiesAsync(order.Id, ct);
            if (order.Lines.Any(l => here.TryGetValue(l.Id, out var count) && l.Quantity - cameBack.GetValueOrDefault(l.Id) - goodsReturn.Lines.Where(r => r.OrderLineId == l.Id).Sum(r => r.Quantity) < count))
            {
                return RepairErrors.InRepair;
            }
        }

        returns.Add(goodsReturn);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintException e) when (e.Constraint == UniqueConstraints.ReturnId)
        {
            // A return and an exchange with the same ID arrived at the same moment.
            return RequestFingerprint.Reused;
        }

        await points.RecordReturnAsync(order, goodsReturn.Id, ct);
        var sold = order.Lines.ToDictionary(l => l.Id);
        var variants = await catalog.LockVariantsAsync(
            [.. goodsReturn.Lines.SelectMany(l => sold[l.OrderLineId].GetParts().Select(p => p.VariantId).Prepend(sold[l.OrderLineId].VariantId)).Concat(alsoLock).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var earlier = await db.Query<Return>().Where(r => r.OrderId == order.Id && r.Id != goodsReturn.Id).Select(r => r.Id).ToListAsync(ct);
        var stocked = await inventory.TakeBackAsync(goodsReturn.Id, order.Id, earlier, goodsReturn.LocationId,
        [
            .. goodsReturn.Lines.SelectMany(l => Ingredients.GoodsOf(sold[l.OrderLineId], l.Quantity, variants.Value)
                .Select(goods => new TakenBackLine(goods, l.Condition == ReturnCondition.Resellable, l.Condition == ReturnCondition.Lost))),
        ], ct);
        return stocked.IsSuccess ? goodsReturn : stocked.Error;
    }
}
