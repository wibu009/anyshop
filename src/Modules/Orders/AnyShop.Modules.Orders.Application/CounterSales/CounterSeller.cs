using System.Collections.ObjectModel;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.CounterSales;

/// <summary>The steps that a quote, a sale and an exchange have in common.</summary>
internal sealed class CounterSeller(
    IOrderRepository orders, ICatalog catalog, IInventory inventory, ISettings settings, ICurrentAccess access, IUnitOfWork unitOfWork, ICurrentActor currentActor,
    Currency currency, TimeProvider clock)
{
    /// <summary>Prices the sale. For a real sale, the variants must be locked.</summary>
    public async Task<Result<IReadOnlyList<OrderLine>>> PriceAsync(
        Guid locationId, SaleContent sale, IReadOnlyDictionary<Guid, VariantInfo> variants, CancellationToken ct)
    {
        if (sale.Lines.FirstOrDefault(l => variants[l.VariantId].HasSerials != l.Serial is not null) is { } wrong)
        {
            return SaleErrors.WrongTracking(variants[wrong.VariantId]);
        }

        var units = await inventory.FindUnitsAsync(
            locationId, [.. sale.Lines.Where(l => l.Serial is not null).Select(l => new SerialNumber(l.VariantId, l.Serial!))], ct);
        if (!units.IsSuccess)
        {
            return units.Error;
        }

        var items = sale.Lines.Select(line =>
        {
            var variant = variants[line.VariantId];
            var unit = line.Serial is null ? null : units.Value[new SerialNumber(line.VariantId, line.Serial)];
            return new PricedItem(variant.Id, variant.ProductName, variant.Options, variant.Sku, unit?.Id, unit?.Serial, line.Quantity!.Value,
                unit?.Price ?? variant.CounterPrice, unit?.UnitCost ?? variant.AverageCost, variant.TaxRate, line.Discount);
        });
        return SalePricing.Price([.. items], sale.Discount, new PricingRules(
            await settings.GetAsync(OrderSettings.PricesIncludeTax, ct),
            Math.Min(await settings.GetAsync(OrderSettings.MaxDiscountPercent, ct), access.Get().MaxDiscountPercent)), currency);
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

        var lines = await PriceAsync(locationId, sale, variants, ct);
        if (!lines.IsSuccess)
        {
            return lines.Error;
        }

        var now = clock.GetUtcNow();
        var returnDays = await settings.GetAsync(OrderSettings.ReturnDays, ct);
        var terms = new SaleTerms(await settings.GetAsync(OrderSettings.PricesIncludeTax, ct), 
            returnDays > 0 ? (await BusinessCalendar.LoadAsync(settings, ct)).EndAfter(now, (int)returnDays) : null);
        return Order.SellAtCounter(id, await orders.NextNumberAsync("C", ct), locationId, currency, lines.Value, terms,
            sale.HasDiscount ? sale.DiscountReason : null, exchangeReturnId, currentActor.Get(), fingerprint, now);
    }

    /// <summary>Saves the order and takes its goods out of stock.</summary>
    public async Task<Result> HandOverAsync(Order order, IReadOnlyDictionary<Guid, VariantInfo> variants, CancellationToken ct)
    {
        orders.Add(order);
        await unitOfWork.SaveChangesAsync(ct);
        return await inventory.IssueForSaleAsync(order.Id, order.LocationId,
            [.. order.Lines.Select(l => new StockLine(variants[l.VariantId], l.Quantity, l.UnitCost, l.UnitId))], ct);
    }

    /// <summary>For reading only. A sale locks the variants instead.</summary>
    public async Task<Result<IReadOnlyList<OrderLine>>> QuoteAsync(Guid locationId, SaleContent sale, CancellationToken ct)
    {
        var location = await inventory.CheckLocationAsync(locationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var variants = await catalog.GetVariantsAsync(sale.VariantIds, ct);
        return variants.IsSuccess ? await PriceAsync(locationId, sale, variants.Value, ct) : variants.Error;
    }
}
