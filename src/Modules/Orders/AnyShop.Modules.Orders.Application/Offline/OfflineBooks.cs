using System.Collections.ObjectModel;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Offline.SyncSale;
using AnyShop.Modules.Orders.Domain.Offline;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Offline;

/// <summary>Turns what a till sent into an order, its payment and its stock movements, and writes down what does not fit.</summary>
internal sealed class OfflineBooks(
    IOrderRepository orders, ICatalog catalog, IInventory inventory, IPayments payments, ISettings settings, IUnitOfWork unitOfWork,
    ICurrentActor actor, Currency currency, TimeProvider clock)
{
    /// <summary>Clocks of computers are never exactly the same.</summary>
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(5);

    /// <returns>An error if it cannot become an order. Nothing was changed then.</returns>
    public async Task<Result> RecordAsync(OfflineSale sale, OfflineTill till, SyncSaleCommand content, CancellationToken ct)
    {
        var variants = await catalog.LockVariantsAsync([.. content.Lines!.Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var units = await inventory.FindAnyUnitsAsync(
            [.. content.Lines!.Where(l => l.Serial is not null).Select(l => new SerialNumber(l.VariantId, SerialNumber.Clean(l.Serial)))], ct);
        var problems = new List<string>();
        var items = content.Lines!.ConvertAll(line => ToItem(line, variants.Value[line.VariantId], units, problems));
        var lines = SalePricing.Price(items, content.Discount, new PricingRules(content.PricesIncludeTax!.Value, MaxDiscountPercent: 100), currency);
        if (!lines.IsSuccess)
        {
            return lines.Error;
        }

        var limit = await settings.GetAsync(OrderSettings.MaxDiscountPercent, ct);
        if (!SalePricing.Price(items, content.Discount, new PricingRules(content.PricesIncludeTax.Value, limit), currency).IsSuccess)
        {
            problems.Add($"The discounts take more than {DecimalText.Format(limit)}% off.");
        }

        var now = clock.GetUtcNow();
        if (sale.SoldAt > now + ClockTolerance)
        {
            problems.Add("The clock of the till is wrong: it says that the sale is in the future.");
        }
        else if (sale.SoldAt > content.PricesFrom!.Value.AddHours((double)await settings.GetAsync(OrderSettings.OfflineHours, ct)) + ClockTolerance)
        {
            problems.Add("The price list of the till was too old.");
        }

        var soldAt = sale.SoldAt < now ? sale.SoldAt : now;
        var returnDays = await settings.GetAsync(OrderSettings.ReturnDays, ct);
        var order = Order.SellAtCounter(sale.Id, await TakeNumberAsync(sale, till, problems, ct), till.LocationId, currency, lines.Value,
            new SaleTerms(content.PricesIncludeTax.Value, returnDays > 0 ? soldAt.AddDays((double)returnDays) : null),
            string.IsNullOrWhiteSpace(content.DiscountReason) ? null : content.DiscountReason.Trim(), exchangeReturnId: null, actor.Get(), sale.Fingerprint, soldAt);
        if (order.Total != sale.Total)
        {
            problems.Add($"The customer paid {DecimalText.Format(sale.Total)}, but the products add up to {DecimalText.Format(order.Total)}.");
        }

        orders.Add(order);
        await unitOfWork.SaveChangesAsync(ct);
        problems.AddRange(await inventory.IssueForOfflineSaleAsync(order.Id, order.LocationId,
            [
                .. order.Lines.Where(l => l.UnitId is not null || !variants.Value[l.VariantId].HasSerials)
                    .Select(l => new StockLine(variants.Value[l.VariantId], l.Quantity, l.UnitCost, l.UnitId)),
            ], ct));
        if (sale.Total > 0 && !await payments.RecordOfflineSaleAsync(order.Id, order.LocationId, sale.Total,
            content.CashReceived >= sale.Total ? content.CashReceived : null, content.CashShiftId, soldAt, ct))
        {
            problems.Add(content.CashShiftId is null ? "No cash shift was open for this sale, so its cash belongs to none."
                : $"The cash shift was closed before this sale arrived, so its difference contains {DecimalText.Format(sale.Total)} from this sale.");
        }

        var balance = await payments.GetBalanceAsync(order.Id, ct);
        order.UpdatePaymentStatus(balance.Paid, balance.Refunded);
        sale.Record(problems);
        return Result.Success;
    }

    private static PricedItem ToItem(
        OfflineLine line, VariantInfo variant, IReadOnlyDictionary<SerialNumber, UnitInfo> units, List<string> problems)
    {
        var serial = line.Serial is null ? null : SerialNumber.Clean(line.Serial);
        var unit = serial is null ? null : units.GetValueOrDefault(new SerialNumber(variant.Id, serial));
        if (variant.HasSerials && unit is null)
        {
            problems.Add($"{variant.Label}{(serial is null ? "" : $", serial number {serial}")}: the shop never received this piece. The stock stays as it is.");
        }

        var price = unit?.Price ?? variant.Price;
        if (price != line.UnitPrice)
        {
            problems.Add($"{variant.Label}: sold for {DecimalText.Format(line.UnitPrice!.Value)}, but the price is {DecimalText.Format(price)}.");
        }

        if (variant.TaxRate != line.TaxRate)
        {
            problems.Add($"{variant.Label}: sold with {DecimalText.Format(line.TaxRate!.Value)}% tax, but it is {DecimalText.Format(variant.TaxRate)}%.");
        }

        return new PricedItem(variant.Id, variant.ProductName, variant.Options, variant.Sku, unit?.Id, serial, serial is null ? line.Quantity!.Value : 1,
            line.UnitPrice!.Value, unit?.UnitCost ?? variant.AverageCost, line.TaxRate!.Value, line.Discount);
    }

    private async Task<string> TakeNumberAsync(OfflineSale sale, OfflineTill till, List<string> problems, CancellationToken ct)
    {
        if (sale.Number.StartsWith(till.Prefix, StringComparison.Ordinal) && !await orders.IsNumberTakenAsync(sale.Number, ct))
        {
            return sale.Number;
        }

        var number = await orders.NextNumberAsync("C", ct);
        problems.Add($"The number {sale.Number} on the receipt belongs to another sale. This one is {number} here.");
        return number;
    }
}
