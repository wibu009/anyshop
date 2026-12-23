using AnyShop.Modules.Catalog;
using AnyShop.Modules.Inventory;
using AnyShop.Modules.Payments;
using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders;

/// <param name="OrderLineIds">Whole lines come back until partial returns exist (milestone 3).</param>
public sealed record ReturnRequest(Guid Id, Guid OrderId, List<Guid>? OrderLineIds);

internal sealed class CounterReturns(
    AnyShopDbContext db, ICatalog catalog, IInventory inventory, IPayments payments,
    ICurrentActor currentActor, TimeProvider clock)
{
    /// <summary>Takes goods back, returns them to stock and refunds the cash in one transaction.</summary>
    public async Task<bool> ReturnAsync(ReturnRequest request, CancellationToken ct)
    {
        var lineIds = request.OrderLineIds ?? [];
        var checks = new InputChecks();
        RequestIds.Check(checks, request.Id);
        checks.That(lineIds.Count > 0, "orderLineIds", "Choose at least one product to return.");
        checks.That(lineIds.Distinct().Count() == lineIds.Count, "orderLineIds", "A product appears twice.");
        checks.ThrowIfAny();
        var fingerprint = RequestIds.Fingerprint(new { request.OrderId, Lines = lineIds.Order() });

        return await db.InTransactionAsync($"return:{request.Id}", async () =>
        {
            var existing = await db.Set<Return>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == request.Id, ct);
            if (existing is not null)
            {
                RequestIds.CheckSameContent(existing.Fingerprint, fingerprint);
                return false;
            }

            // Returns of one order take turns here, so the second one sees what the first took back (rule 7.1).
            await db.Database.ExecuteSqlAsync($"SELECT 1 FROM orders WHERE id = {request.OrderId} FOR UPDATE", ct);
            var order = await db.Set<Order>().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == request.OrderId, ct)
                ?? throw RuleException.NotFound("This order does not exist.");
            var lines = order.Lines.Where(l => lineIds.Contains(l.Id)).ToList();
            if (lines.Count != lineIds.Count)
            {
                throw RuleException.NotFound("This order has no such product line.");
            }

            var returned = await db.Set<ReturnLine>().Where(l => lineIds.Contains(l.OrderLineId))
                .Select(l => l.OrderLineId).ToListAsync(ct);
            if (lines.FirstOrDefault(l => returned.Contains(l.Id)) is { } again)
            {
                throw new RuleException("already_returned", $"\"{again.ProductName}\" was already returned.");
            }

            var goodsReturn = new Return
            {
                Id = request.Id, OrderId = order.Id, LocationId = order.LocationId, CreatedAt = clock.GetUtcNow(),
                Actor = currentActor.Get(), Fingerprint = fingerprint,
            };
            goodsReturn.Lines.AddRange(lines.Select(l => new ReturnLine
            {
                Id = Guid.CreateVersion7(), OrderLineId = l.Id, Quantity = l.Quantity, Condition = ReturnCondition.Resellable,
            }));
            db.Add(goodsReturn);
            await db.SaveChangesAsync(ct);

            var variants = await catalog.LockVariantsAsync([.. lines.Select(l => l.VariantId)], ct);
            await inventory.TakeBackAsync(goodsReturn.Id, goodsReturn.LocationId,
                [.. lines.Select(l => new StockLine(variants[l.VariantId], l.Quantity, l.UnitCost))], ct);

            await payments.RefundCashAsync(order.Id, goodsReturn.Id, lines.Sum(l => l.LineTotal), ct);
            var money = await payments.GetMoneyAsync(order.Id, ct);
            order.PaymentStatus = PaymentStatuses.Calculate(order.Total, money.Paid, money.Refunded);
            return true;
        }, ct);
    }
}
