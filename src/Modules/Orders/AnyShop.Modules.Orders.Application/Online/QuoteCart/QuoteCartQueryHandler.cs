using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.QuoteCart;

internal sealed class QuoteCartQueryHandler(
    OnlineSeller seller, ICatalog catalog, IAvailability availability, ISettings settings, IWebShop shop, Currency currency) : IQueryHandler<QuoteCartQuery, CartResponse>
{
    public async Task<Result<CartResponse>> HandleAsync(QuoteCartQuery query, CancellationToken ct)
    {
        var location = await seller.FindLocationAsync(ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var ids = query.Lines!.ConvertAll(l => l.VariantId);
        var variants = await catalog.GetVariantsAsync(ids, ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var most = await shop.GetMostPiecesAsync(ct);
        var inStock = await availability.GetAsync(ids, ct);
        var available = ids.ToDictionary(id => id, id => variants.Value[id] is { IsOnline: true, IsArchived: false }
            ? Math.Clamp(inStock.GetValueOrDefault(id), 0, most) : 0);

        // Priced without looking at single pieces, so a cart with a problem still shows its prices.
        var includeTax = await settings.GetAsync(OrderSettings.PricesIncludeTax, ct);
        var priced = SalePricing.Price([.. query.Lines!.Select(l =>
        {
            var v = variants.Value[l.VariantId];
            return new PricedItem(v.Id, v.ProductName, v.Options, v.Sku, null, null, l.Quantity!.Value, v.Price, 0, v.TaxRate, null);
        })], null, new PricingRules(includeTax, 0), currency);
        if (!priced.IsSuccess)
        {
            return priced.Error;
        }

        var goods = priced.Value.Sum(l => l.LineTotal);
        var fee = await seller.GetDeliveryFeeAsync(query.Delivery, goods, ct);
        var freeFrom = await settings.GetAsync(WebShop.FreeDeliveryFrom, ct);
        var problems = query.Lines!.Where(l => l.Quantity > available[l.VariantId])
            .Select(l => (variants.Value[l.VariantId].Label, Left: available[l.VariantId]))
            .Select(l => l.Left == 0 ? $"\"{l.Label}\" is sold out." : $"You can order at most {DecimalText.Format(l.Left)} of \"{l.Label}\".");
        return new CartResponse(currency.Code,
            [.. priced.Value.Select(l => new CartLineResponse(l.VariantId, l.ProductName, l.Options, l.Quantity, available[l.VariantId], l.UnitPrice, l.LineTotal))],
            goods, priced.Value.Sum(l => l.TaxAmount), includeTax, fee, goods + fee, freeFrom > 0 ? freeFrom : null,
            await seller.GetDeliveryMethodsAsync(ct), await seller.GetPaymentChoicesAsync(ct), await settings.GetAsync(WebShop.HoursToPay, ct), [.. problems]);
    }
}
