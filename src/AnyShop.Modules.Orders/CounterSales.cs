using AnyShop.Modules.Catalog;
using AnyShop.Modules.Inventory;
using AnyShop.Modules.Payments;
using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders;

public sealed record SaleLineRequest(Guid VariantId, decimal? Quantity);
public sealed record QuoteRequest(List<SaleLineRequest>? Lines);
public sealed record QuoteLineResponse(Guid VariantId, decimal Quantity, decimal UnitPrice, decimal LineTotal);
public sealed record QuoteResponse(string Currency, decimal Total, IReadOnlyList<QuoteLineResponse> Lines);

/// <param name="ExpectedTotal">The total the customer saw. The sale fails if the server's total differs (rule 5.10).</param>
public sealed record SellRequest(Guid Id, Guid LocationId, List<SaleLineRequest>? Lines, decimal? ExpectedTotal);

internal sealed class CounterSales(
    AnyShopDbContext db, ICatalog catalog, IInventory inventory, IPayments payments, Currency currency, TimeProvider clock)
{
    private const int MaxLines = 200;

    private sealed record PricedLine(VariantInfo Variant, decimal Quantity, decimal Total);

    public async Task<QuoteResponse> QuoteAsync(QuoteRequest request, CancellationToken ct)
    {
        var lines = request.Lines ?? [];
        var checks = new InputChecks();
        CheckLines(checks, lines);
        checks.ThrowIfAny();

        var priced = Price(lines, await catalog.GetVariantsAsync([.. lines.Select(l => l.VariantId)], ct));
        return new QuoteResponse(currency.Code, priced.Sum(l => l.Total),
            [.. priced.Select(l => new QuoteLineResponse(l.Variant.Id, l.Quantity, l.Variant.Price, l.Total))]);
    }

    /// <summary>Saves the order, its payment and its stock movements together, or nothing at all.</summary>
    public async Task<bool> SellAsync(SellRequest request, CancellationToken ct)
    {
        var lines = request.Lines ?? [];
        var checks = new InputChecks();
        RequestIds.Check(checks, request.Id);
        CheckLines(checks, lines);
        checks.That(request.ExpectedTotal is not null, "expectedTotal", "The total shown to the customer is required.");
        checks.ThrowIfAny();

        return await db.InTransactionAsync($"order:{request.Id}", async () =>
        {
            if (await db.Set<Order>().AnyAsync(o => o.Id == request.Id, ct))
            {
                return false;
            }

            await inventory.GetLocationNameAsync(request.LocationId, ct);
            var priced = Price(lines, await catalog.LockVariantsAsync([.. lines.Select(l => l.VariantId)], ct));
            var total = priced.Sum(l => l.Total);
            if (total != request.ExpectedTotal)
            {
                throw new RuleException("total_changed",
                    $"The total is now {DecimalStringConverter.Format(total)} {currency.Code}, not "
                    + $"{DecimalStringConverter.Format(request.ExpectedTotal!.Value)}. A price has changed. Nothing was sold; check the new total and try again.");
            }

            var order = new Order
            {
                Id = request.Id, Number = await NextNumberAsync(ct), Channel = OrderChannel.Counter,
                LocationId = request.LocationId, Status = OrderStatus.Completed, PaymentStatus = PaymentStatus.Paid,
                FulfillmentStatus = FulfillmentStatus.Fulfilled, Currency = currency.Code, Total = total,
                CreatedAt = clock.GetUtcNow(),
            };
            order.Lines.AddRange(priced.Select((line, index) => new OrderLine
            {
                Id = Guid.CreateVersion7(), Position = index + 1, VariantId = line.Variant.Id,
                ProductName = line.Variant.ProductName, Sku = line.Variant.Sku,
                Quantity = line.Quantity, UnitPrice = line.Variant.Price, LineTotal = line.Total,
            }));
            db.Add(order);
            await db.SaveChangesAsync(ct);

            await inventory.IssueForSaleAsync(
                order.Id, order.LocationId, [.. priced.Select(l => new StockLine(l.Variant, l.Quantity))], ct);
            await payments.RecordCashPaymentAsync(order.Id, total, ct);
            return true;
        }, ct);
    }

    private static void CheckLines(InputChecks checks, List<SaleLineRequest> lines)
    {
        checks.That(lines.Count is > 0 and <= MaxLines, "lines", $"A sale needs 1 to {MaxLines} products.");
        checks.That(lines.DistinctBy(l => l.VariantId).Count() == lines.Count, "lines",
            "A product appears twice. Change its quantity instead.");
        foreach (var (index, line) in lines.Index())
        {
            Quantity.Check(checks, line.Quantity, $"lines.{index}.quantity");
        }
    }

    private List<PricedLine> Price(List<SaleLineRequest> lines, IReadOnlyDictionary<Guid, VariantInfo> variants) =>
        [.. lines.Select(line =>
        {
            var variant = variants[line.VariantId];
            return new PricedLine(variant, line.Quantity!.Value, currency.Round(variant.Price * line.Quantity.Value));
        })];

    private async Task<string> NextNumberAsync(CancellationToken ct)
    {
        var next = await db.Database.SqlQuery<long>($"SELECT nextval('order_numbers') AS \"Value\"").SingleAsync(ct);
        return $"C-{next:D6}";
    }
}
