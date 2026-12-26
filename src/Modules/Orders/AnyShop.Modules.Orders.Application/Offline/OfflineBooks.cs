using System.Collections.ObjectModel;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Offline.SyncSale;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Offline;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Offline;

/// <summary>Turns what a till sent into an order, its payment and its stock movements, and writes down what does not fit.</summary>
internal sealed class OfflineBooks(
    IOrderRepository orders, ICatalog catalog, IPriceList prices, IInventory inventory, IPayments payments, IColleagues colleagues, ShopRules shopRules, ISettings settings,
    IUnitOfWork unitOfWork, ICurrentAccess access, Currency currency)
{
    /// <summary>Clocks of computers are never exactly the same.</summary>
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(5);

    /// <returns>An error if it cannot become an order. Nothing was changed then.</returns>
    public async Task<Result> RecordAsync(OfflineSale sale, OfflineTill till, SyncSaleCommand content, CancellationToken ct)
    {
        var checks = new InputChecks();
        SaleContent.Validate(content.Lines!.ConvertAll(l => new SaleLine(l.VariantId, l.Quantity, l.Serial, l.Discount, l.Extras, l.Note)), content.Discount, content.DiscountReason,
            currency, checks);
        currency.CheckUnitAmount(checks, content.Total, "total", "The total");
        foreach (var (index, line) in content.Lines!.Index())
        {
            currency.CheckUnitAmount(checks, line.UnitPrice, $"lines.{index}.unitPrice", "The price");
            Percentage.Check(checks, line.TaxRate, $"lines.{index}.taxRate", "The tax");
            if (line.RuleDiscount is { } less)
            {
                currency.CheckUnitAmount(checks, less, $"lines.{index}.ruleDiscount", "The discount of the rules");
            }
        }

        TransferPart.Check(checks, content.Transfer, currency);
        checks.That(content.Transfer is null || content.Transfer.Amount <= content.Total, "transfer", "The transfer is more than the total.");
        checks.That((content.Rules?.Count ?? 0) <= 200, "rules", "These are too many rules.");
        foreach (var rule in content.Rules ?? [])
        {
            if (rule is null)
            {
                checks.That(false, "rules", "This is not a rule.");
                continue;
            }

            currency.CheckUnitAmount(checks, rule.Amount, "rules", "The discount of a rule");
            checks.That(Enum.IsDefined(rule.Do) && rule.Key is { Length: > 0 and <= 100 } && rule.Name is { Length: > 0 and <= 80 } && (rule.Text is null or { Length: <= 200 }), "rules", "This is not a rule.");
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        var variants = await catalog.LockVariantsAsync([.. content.Lines!.Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        // The till refuses it as well, so this never was a sale.
        if (content.Lines!.Select(l => variants.Value[l.VariantId].CheckQuantity(l.Quantity)).FirstOrDefault(p => p is not null) is { } divided)
        {
            return divided;
        }

        var units = await inventory.FindAnyUnitsAsync(till.LocationId,
            [.. content.Lines!.Where(l => l.Serial is not null).Select(l => new SerialNumber(l.VariantId, SerialNumber.Clean(l.Serial)))], ct);
        var problems = new List<string>();
        // The till knows neither groups nor quantities, only what is on the shelf of its location.
        var shelf = await prices.GetAsync([.. content.Lines!.Select(l => new PricedQuantity(variants.Value[l.VariantId], 0))], new PricePlace(till.LocationId), ct, content.PricesFrom);
        var items = content.Lines!.ConvertAll(line => ToItem(line, variants.Value[line.VariantId], shelf[line.VariantId], units, problems));
        var lines = SalePricing.Price(items, content.Discount, new PricingRules(content.PricesIncludeTax!.Value, MaxDiscountPercent: 100), currency);
        if (!lines.IsSuccess)
        {
            return lines.Error;
        }

        await CheckRulesAsync(sale, content, items, problems, ct);
        var soldAt = await CheckTimeAsync(sale, content, problems, ct);
        await CompareShopRulesAsync(content, items, variants.Value, soldAt, problems, ct);
        problems.AddRange((await inventory.GetCountedSinceAsync(till.LocationId, [.. items.SelectMany(i => i.Ingredients.Select(x => x.VariantId).Prepend(i.VariantId)).Distinct()], soldAt, ct))
            .Select(id => $"{variants.Value[id].Label}: it was counted after this sale and before the sale arrived, so the goods may have left the stock twice. Count them again."));
        var returnDays = await settings.GetAsync(OrderSettings.ReturnDays, ct);
        var order = Order.SellAtCounter(sale.Id, await TakeNumberAsync(sale, till, content.Number!.Trim(), problems, ct), till.LocationId, currency, lines.Value,
            new SaleTerms(content.PricesIncludeTax.Value, returnDays > 0 ? (await BusinessCalendar.LoadAsync(settings, ct)).EndAfter(soldAt, (int)returnDays) : null),
            string.IsNullOrWhiteSpace(content.DiscountReason) ? null : content.DiscountReason.Trim(), exchangeReturnId: null, access.Get().Actor, sale.Fingerprint, soldAt);
        order.Remember((content.Rules ?? []).Select(r => new RuleRecord(r.Key!, r.Name!, r.Do, r.Amount, r.Text)));
        if (order.Total != sale.Total)
        {
            problems.Add($"The customer paid {DecimalText.Format(sale.Total)}, but the products add up to {DecimalText.Format(order.Total)}.");
        }

        orders.Add(order);
        await unitOfWork.SaveChangesAsync(ct);
        problems.AddRange(await inventory.IssueForOfflineSaleAsync(order.Id, order.LocationId,
            [
                .. order.Lines.Where(l => l.UnitId is not null || !variants.Value[l.VariantId].HasSerials)
                    .SelectMany(l => Ingredients.GoodsOf(l, l.Quantity, variants.Value)).Select(l => l with { GoneSince = soldAt }),
            ], ct));
        await inventory.UseIngredientsAsync(order.Id, order.LocationId, [.. Ingredients.Of(order, variants.Value).Select(l => l with { GoneSince = soldAt })], ct);
        if (sale.Total > 0)
        {
            var transfer = content.Transfer?.ToPayment();
            var inCash = sale.Total - (transfer?.Amount ?? 0);
            if (transfer is not null && !await MayTakeTransfersAsync(sale, ct))
            {
                problems.Add($"This person may not take bank transfers. Check that {DecimalText.Format(transfer.Amount)} arrived on the bank account.");
            }

            var cash = await payments.RecordOfflineSaleAsync(new SalePayment(order.Id, order.LocationId, content.CashShiftId, inCash,
                CashReceived: content.CashReceived >= inCash ? content.CashReceived : null, Transfer: transfer), soldAt, ct);
            if (cash != OfflineCash.InShift)
            {
                problems.Add(cash == OfflineCash.NoShift ? "No cash shift was open for this sale, so its cash belongs to none."
                    : $"The cash shift was closed before this sale arrived, so its difference contains {DecimalText.Format(inCash)} from this sale.");
            }
        }

        var balance = await payments.GetBalanceAsync(order.Id, ct);
        order.UpdatePaymentStatus(balance.Paid, balance.Refunded);
        sale.Record(problems);
        return Result.Success;
    }

    /// <summary>Both the person who sold it and the one who sent it, because the server cannot check who sold it.</summary>
    private async Task<bool> MayTakeTransfersAsync(OfflineSale sale, CancellationToken ct) =>
        CounterPayments.MayTakeTransfers.Check(access.Get()) is null
        && (sale.SoldBy == sale.ReceivedBy.Id || await colleagues.MayTakeTransfersAsync(sale.SoldBy, ct));

    /// <summary>What the shop and the roles allow. A till can ignore it, so a person has to see it.</summary>
    private async Task CheckRulesAsync(
        OfflineSale sale, SyncSaleCommand content, IReadOnlyList<PricedItem> items, List<string> problems, CancellationToken ct)
    {
        var hasDiscount = content.Discount is not null || items.Any(i => i.Discount is not null);
        if (hasDiscount)
        {
            // Of the person who sold it and of the one who sent it, because the server cannot check who sold it.
            var limit = new[]
            {
                await settings.GetAsync(OrderSettings.MaxDiscountPercent, ct), await colleagues.FindMaxDiscountAsync(sale.SoldBy, ct) ?? 0,
                await colleagues.FindMaxDiscountAsync(sale.ReceivedBy.Id, ct) ?? 0,
            }.Min();
            if (!SalePricing.Price(items, content.Discount, new PricingRules(content.PricesIncludeTax!.Value, limit), currency).IsSuccess)
            {
                problems.Add($"The discounts take more than {DecimalText.Format(limit)}% off, the most that is allowed for this person.");
            }

            if (string.IsNullOrWhiteSpace(content.DiscountReason) && await settings.GetAsync(OrderSettings.DiscountReasonRequired, ct))
            {
                problems.Add("Nobody wrote down why there is a discount.");
            }
        }

        if (content.PricesIncludeTax != await settings.GetAsync(OrderSettings.PricesIncludeTax, ct))
        {
            problems.Add(content.PricesIncludeTax!.Value ? "The till took the tax as a part of the prices, but the shop adds it." : "The till added the tax to the prices, but they include it.");
        }
    }

    /// <summary>The customer has paid already, so a difference only goes to a person (rule 8.1).</summary>
    private async Task CompareShopRulesAsync(
        SyncSaleCommand content, IReadOnlyList<PricedItem> items, IReadOnlyDictionary<Guid, VariantInfo> variants, DateTimeOffset soldAt, List<string> problems, CancellationToken ct)
    {
        var (_, outcome) = await shopRules.ApplyAsync(items, variants, RulePlace.Counter, coupon: null, ct, soldAt);
        var (taken, right) = (items.Sum(i => i.RuleDiscount), outcome.Discounts.Sum());
        if (taken != right)
        {
            problems.Add($"The rules of the shop took {DecimalText.Format(taken)} off, but now they would take {DecimalText.Format(right)} off.");
        }
        else if (!items.Select(i => i.RuleDiscount).SequenceEqual(outcome.Discounts))
        {
            problems.Add("The rules of the shop took the right amount off, but from other products. A return would give back a wrong amount.");
        }
        else if (!(content.Rules ?? []).Where(r => r.Amount > 0).Select(r => (r.Key!, r.Amount)).ToHashSet().SetEquals(outcome.Applied.Where(a => a.Amount > 0).Select(a => (a.Rule.Key, a.Amount))))
        {
            problems.Add("The till names other rules for the discount than the shop has now.");
        }

        problems.AddRange(outcome.ToConfirm.Where(r => (content.Rules ?? []).TrueForAll(c => c.Do != RuleAction.Confirm || c.Key != r.Key))
            .Select(r => $"Nobody confirmed the rule \"{r.Name}\": {r.Then.Text}"));

        if (outcome.Refusal is { } refusal)
        {
            problems.Add($"The rule \"{refusal.Name}\" would have refused this sale: {refusal.Then.Text}");
        }
    }

    /// <returns>The time of the sale. If the clock of the till cannot be right, the time when it arrived.</returns>
    private async Task<DateTimeOffset> CheckTimeAsync(OfflineSale sale, SyncSaleCommand content, List<string> problems, CancellationToken ct)
    {
        var (now, pricesFrom) = (sale.ReceivedAt, content.PricesFrom!.Value);
        // The time of the prices comes from the server, so nothing can have been sold with them earlier.
        if (sale.SoldAt > now + ClockTolerance || sale.SoldAt < pricesFrom - ClockTolerance || pricesFrom > now + ClockTolerance)
        {
            problems.Add($"The clock of the till is wrong: it says {sale.SoldAt:yyyy-MM-dd HH:mm} UTC. The sale counts for the time when it arrived.");
            return now;
        }

        if (sale.SoldAt > pricesFrom.AddHours((double)await settings.GetAsync(OrderSettings.OfflineHours, ct)) + ClockTolerance)
        {
            problems.Add("The price list of the till was too old.");
        }

        return sale.SoldAt < now ? sale.SoldAt : now;
    }

    private static PricedItem ToItem(
        OfflineLine line, VariantInfo variant, decimal shelfPrice, IReadOnlyDictionary<SerialNumber, (UnitInfo Unit, bool IsHere)> units, List<string> problems)
    {
        var serial = line.Serial is null ? null : SerialNumber.Clean(line.Serial);
        var (unit, isHere) = serial is null ? default : units.GetValueOrDefault(new SerialNumber(variant.Id, serial));
        if (unit is not null && !isHere)
        {
            // Nobody knows which of two sales is right. The piece can leave the stock only once (rule 8.3).
            problems.Add($"{variant.Label}, serial number {serial}: it was not in stock here, so it may have been sold twice. The stock stays as it is.");
        }
        else if (variant.HasSerials && unit is null)
        {
            problems.Add($"{variant.Label}{(serial is null ? "" : $", serial number {serial}")}: the shop never received this piece. The stock stays as it is.");
        }

        var (item, unclear) = new Extras(line.Extras, line.Note).AddTo(new PricedItem(variant.Id, variant.ProductName, variant.Options, variant.Sku, isHere ? unit!.Id : null, serial,
            serial is null ? line.Quantity!.Value : 1, unit?.Price ?? shelfPrice, unit?.UnitCost ?? variant.AverageCost, line.TaxRate!.Value, line.Discount), variant);
        if (unclear is not null)
        {
            problems.Add($"{variant.Label}: what the customer chose does not fit what the shop offers now. Look at the receipt.");
        }

        var price = item.UnitPrice;
        if (price != line.UnitPrice)
        {
            problems.Add($"{variant.Label}: sold for {DecimalText.Format(line.UnitPrice!.Value)}, but the price is {DecimalText.Format(price)}.");
        }

        if (variant.TaxRate != line.TaxRate)
        {
            problems.Add($"{variant.Label}: sold with {DecimalText.Format(line.TaxRate!.Value)}% tax, but it is {DecimalText.Format(variant.TaxRate)}%.");
        }

        return item with { UnitPrice = line.UnitPrice!.Value, RuleDiscount = line.RuleDiscount ?? 0 };
    }

    private async Task<string> TakeNumberAsync(OfflineSale sale, OfflineTill till, string printed, List<string> problems, CancellationToken ct)
    {
        if (sale.Number == printed && printed.StartsWith(till.Prefix, StringComparison.Ordinal) && !await orders.IsNumberTakenAsync(sale.Number, ct))
        {
            return sale.Number;
        }

        var number = await orders.NextNumberAsync("C", ct);
        problems.Add($"The number {sale.Number} on the receipt belongs to another sale or till. This one is {number} here.");
        return number;
    }
}
