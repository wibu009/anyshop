using System.Collections.ObjectModel;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.CounterSales;

/// <summary>The steps that a quote, a sale and an exchange have in common.</summary>
internal sealed class CounterSeller(
    IOrderRepository orders, PointsDesk points, PriceGroups groups, ICatalog catalog, IPriceList prices, IInventory inventory, ShopRules rules, ISettings settings, ICurrentAccess access, IReadDb db, IUnitOfWork unitOfWork, ICurrentActor currentActor,
    Currency currency, TimeProvider clock)
{
    /// <summary>Prices the sale. For a real sale, the variants must be locked.</summary>
    public async Task<Result<PricedSale>> PriceAsync(
        Guid locationId, SaleContent sale, IReadOnlyDictionary<Guid, VariantInfo> variants, bool isForReal, CancellationToken ct)
    {
        if (sale.Lines.FirstOrDefault(l => variants[l.VariantId].HasSerials != l.Serial is not null) is { } wrong)
        {
            return SaleErrors.WrongTracking(variants[wrong.VariantId]);
        }

        if (sale.Lines.Where(l => l.Ordered is null).Select(l => variants[l.VariantId]).FirstOrDefault(v => v.IsIngredient) is { } ingredient)
        {
            return SaleErrors.IsIngredient(ingredient);
        }

        // Only a sale with its tab knows these lines.
        if (sale.Lines.Any(l => l.TabLineId is not null && l.Ordered is null))
        {
            return TabErrors.NotFound;
        }

        var units = await inventory.FindUnitsAsync(
            locationId, [.. sale.Lines.Where(l => l.Serial is not null).Select(l => new SerialNumber(l.VariantId, l.Serial!))], ct);
        if (!units.IsSuccess)
        {
            return units.Error;
        }

        var asked = sale.Lines.Where(l => l.Ordered is null).ToList();
        var group = sale.IsForTable ? null : sale.Exchanged is { } exchanged ? await groups.OfOrderAsync(exchanged, ct) : await groups.OfCustomerAsync(sale.CustomerId, ct);
        var now = await prices.GetAsync([.. asked.Select(l => new PricedQuantity(variants[l.VariantId], sale.IsForTable ? 0 : l.Quantity ?? 1))], new PricePlace(locationId, group), ct);
        var items = sale.Lines.Select(line =>
        {
            var variant = variants[line.VariantId];
            var unit = line.Serial is null ? null : units.Value[new SerialNumber(line.VariantId, line.Serial)];
            return line.Ordered is { } ordered ? (Item: Extras.MadeOf(ordered.ToItem(line.Quantity!.Value, variant.AverageCost, variant.TaxRate, line.Discount), variant, ordered.Extras.Select(e => e.Id), [.. ordered.Parts.Select(p => p with { UnitCost = variants[p.VariantId].AverageCost })]), Problem: variant.CheckQuantity(line.Quantity))
                : line.Choice.AddTo(new PricedItem(variant.Id, variant.ProductName, variant.Options, variant.Sku, unit?.Id, unit?.Serial, line.Quantity!.Value,
                unit?.Price ?? now[variant.Id], unit?.UnitCost ?? variant.AverageCost, variant.TaxRate, line.Discount), variant);
        }).ToList();
        if (items.Select(i => i.Problem).FirstOrDefault(p => p is not null) is { } unclear)
        {
            return unclear;
        }

        var phone = sale is { Code: not null, CustomerId: { } buyer } ? await db.Query<Customer>().Where(c => c.Id == buyer && c.RemovedAt == null).Select(c => c.PhoneKey).SingleOrDefaultAsync(ct) : null;
        var (ruled, outcome) = await rules.ApplyAsync(items.ConvertAll(i => i.Item), variants, RulePlace.Counter, CouponAsk.Of(sale.Code, phone, isForReal), ct);
        if (sale.Lines.All(l => l.Ordered is not null))
        {
            // Guests must be able to pay for what they have. The rules allowed it when they ordered it (rule 5.22).
            outcome = outcome.WithoutQuestions();
        }

        var worth = await points.GetWorthAsync(sale.CustomerId, sale.Points, ct);
        if (!worth.IsSuccess)
        {
            return worth.Error;
        }

        var lines = SalePricing.Price(ruled, sale.Discount, new PricingRules(
            await settings.GetAsync(OrderSettings.PricesIncludeTax, ct),
            Math.Min(await settings.GetAsync(OrderSettings.MaxDiscountPercent, ct), access.Get().MaxDiscountPercent)), currency, worth.Value);
        return lines.IsSuccess ? new PricedSale(lines.Value, outcome) { PointsDiscount = worth.Value } : lines.Error;
    }

    /// <summary>Makes the order of a sale. Nothing is saved yet, so the caller can still compare the total.</summary>
    /// <param name="variants">The variants must be locked.</param>
    public async Task<Result<Order>> TakeOrderAsync(
        Guid id, Guid locationId, SaleContent sale, IReadOnlyDictionary<Guid, VariantInfo> variants, Guid? exchangeReturnId, string fingerprint,
        CancellationToken ct)
    {
        if (sale.HasDiscount && sale.DiscountReason is null && await settings.GetAsync(OrderSettings.DiscountReasonRequired, ct))
        {
            return PricingErrors.ReasonRequired;
        }

        var lines = await PriceAsync(locationId, sale, variants, isForReal: true, ct);
        if (!lines.IsSuccess)
        {
            return lines.Error;
        }

        var allowed = ShopRules.Check(lines.Value.Rules, sale.ConfirmedRules);
        if (!allowed.IsSuccess)
        {
            return allowed.Error;
        }

        var now = clock.GetUtcNow();
        var returnDays = await settings.GetAsync(OrderSettings.ReturnDays, ct);
        var terms = new SaleTerms(await settings.GetAsync(OrderSettings.PricesIncludeTax, ct), 
            returnDays > 0 ? (await BusinessCalendar.LoadAsync(settings, ct)).EndAfter(now, (int)returnDays) : null);
        var order = Order.SellAtCounter(id, await orders.NextNumberAsync("C", ct), locationId, currency, lines.Value.Lines, terms,
            sale.HasDiscount ? sale.DiscountReason : null, exchangeReturnId, currentActor.Get(), fingerprint, now);
        order.Remember(lines.Value.Rules.Applied);
        order.PayWithPoints(sale.Points, lines.Value.PointsDiscount);
        return order;
    }

    /// <summary>Saves the order and takes its goods out of stock.</summary>
    /// <param name="goneSince">Guests of a table have the goods already.</param>
    public async Task<Result> HandOverAsync(Order order, IReadOnlyDictionary<Guid, VariantInfo> variants, CancellationToken ct, DateTimeOffset? goneSince = null)
    {
        orders.Add(order);
        await unitOfWork.SaveChangesAsync(ct);
        var issued = await inventory.IssueForSaleAsync(order.Id, order.LocationId,
            Ingredients.GoodsOf(order, variants, goneSince), ct);
        if (issued.IsSuccess)
        {
            await inventory.UseIngredientsAsync(order.Id, order.LocationId, Ingredients.Of(order, variants), ct);
        }

        return issued;
    }

    /// <summary>For reading only. A sale locks the variants instead.</summary>
    public async Task<Result<PricedSale>> QuoteAsync(Guid locationId, SaleContent sale, CancellationToken ct)
    {
        var location = await inventory.CheckLocationAsync(locationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var variants = await catalog.GetVariantsAsync(sale.VariantIds, ct);
        return variants.IsSuccess ? await PriceAsync(locationId, sale, variants.Value, isForReal: false, ct) : variants.Error;
    }
}

/// <param name="Rules">What the rules of the shop did to the lines, and what they ask for.</param>
internal sealed record PricedSale(IReadOnlyList<OrderLine> Lines, RuleOutcome Rules)
{
    /// <summary>The part of the discount that points paid.</summary>
    public decimal PointsDiscount { get; init; }

    /// <summary>The same sale without the code of the customer, to see whether it is worth anything.</summary>
    public PricedSale? WithoutCode { get; init; }

    public decimal Goods => Lines.Sum(l => l.LineTotal);
}
