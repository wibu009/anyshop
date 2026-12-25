using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Application.Online.Places;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.QuoteCart;

/// <summary>What a cart costs, for the customer and for the staff.</summary>
internal sealed class CartQuoter(
    OnlineSeller seller, DeliveryQuotes quotes, CouponGuesses guesses, DeliveryDates dates, ICatalog catalog, IInventory inventory, IAvailability availability, ISettings settings, IGatewayPayments gateway, Currency currency)
{
    /// <param name="staffPhone">Whose order it is. Only the staff can ask with it, or strangers would learn who used a code.</param>
    public async Task<Result<CartResponse>> QuoteAsync(QuoteCartQuery query, StaffSale? staff, CancellationToken ct, string? staffPhone = null)
    {
        var location = await seller.FindLocationAsync(staff, ct);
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

        var most = await seller.GetMostPiecesAsync(staff, ct);
        var inStock = await availability.GetAsync(ids, ct);
        var available = ids.ToDictionary(id => id, id => OnlineSeller.IsForSale(variants.Value[id], staff)
            ? Math.Clamp(inStock.GetValueOrDefault(id), 0, most) : 0);

        var hasTriedTooMuch = staff is null && !await guesses.MayTryAsync(query.Visitor, query.Code, ct);
        var coupon = hasTriedTooMuch ? null : CouponAsk.Of(query.Code, string.IsNullOrWhiteSpace(staffPhone) ? null : OrderContact.KeyOf(staffPhone), isNamedLater: true);

        // Priced without looking at single pieces, so a cart with a problem still shows its prices.
        var includeTax = await settings.GetAsync(OrderSettings.PricesIncludeTax, ct);
        var priced = await seller.PriceAsync([.. query.Lines!.SelectMany(l =>
        {
            var v = variants.Value[l.VariantId];
            // A product that left the web shop keeps its new price to itself.
            var price = OnlineSeller.IsForSale(v, staff) ? v.WebPrice : 0;
            // The order has a line for every piece with a serial number, and tax is rounded for every line.
            var (lines, each) = v.HasSerials && l.Quantity <= 1000 ? ((int)l.Quantity.Value, 1) : (1, l.Quantity!.Value);
            return Enumerable.Repeat(new PricedItem(v.Id, v.ProductName, v.Options, v.Sku, null, null, each, price, 0, v.TaxRate, null), lines);
        })], variants.Value, staff, coupon, ct);
        if (!priced.IsSuccess)
        {
            return priced.Error;
        }

        var goods = priced.Value.Goods;
        // Only a cart with a problem has nothing to weigh, and then nobody can order either.
        var isDelivery = (query.Delivery ?? DeliveryMethod.Delivery) == DeliveryMethod.Delivery;
        var carriers = isDelivery ? await quotes.GetCarriersAsync(ct) : [];
        var to = query is { Ward: { } ward, Province: { } province } && PlaceList.Has(province, ward) ? new Destination(ward, province) : null;
        QuoteNote? note = null;
        if (carriers.Count > 0 && to is not null)
        {
            var box = await quotes.PackAsync(query.Lines!.Select(l => (variants.Value[l.VariantId], l.Quantity!.Value)), ct);
            note = await quotes.AskAsync(carriers, to, box, goods, query.Visitor, ct);
            if (note is null)
            {
                return WebShopErrors.TooManyPlaces;
            }
        }

        var quote = note?.Quote;
        var needsPlace = carriers.Count > 0 && to is null;
        var sale = await seller.CheckCodeAsync(priced.Value, query.Delivery, quote, isFeeKnown: query.Delivery is not null && !needsPlace, ct);
        goods = sale.Goods;
        var isFree = await seller.IsDeliveryFreeAsync(sale, ct);
        // A total with a fee that nobody knows yet would only be wrong.
        var fee = needsPlace ? 0 : await seller.GetDeliveryFeeAsync(query.Delivery, sale, quote, ct);
        var freeFrom = await settings.GetAsync(WebShop.FreeDeliveryFrom, ct);
        var problems = query.Lines!.Where(l => l.Quantity > available[l.VariantId])
            .Select(l => (Variant: variants.Value[l.VariantId], Left: available[l.VariantId]))
            // Neither does it say what it is called now.
            .Select(l => !OnlineSeller.IsForSale(l.Variant, staff) ? "Something in the cart is not sold here any more. Remove it to go on."
                : l.Left == 0 ? $"\"{l.Variant.Label}\" is sold out." : $"You can order at most {DecimalText.Format(l.Left)} of \"{l.Variant.Label}\".").Distinct()
            .Concat(sale.Rules.Refusal is { } refusal ? [refusal.Then.Text!] : []);
        return new CartResponse(currency.Code,
            [.. sale.Lines.GroupBy(l => l.VariantId).Select(g => new CartLineResponse(g.Key, IsSold(g.Key) ? g.First().ProductName : "", IsSold(g.Key) ? g.First().Options : "", g.Sum(l => l.Quantity),
                available[g.Key], g.First().UnitPrice, g.Sum(l => l.LineTotal)))],
            goods, sale.Lines.Sum(l => l.TaxAmount), includeTax, fee, goods + fee,
            // Without a fee, there is nothing to save.
            freeFrom > 0 && !sale.Rules.HasFreeDelivery && (carriers.Count > 0 || await settings.GetAsync(WebShop.DeliveryFee, ct) > 0) ? freeFrom : null,
            await seller.GetDeliveryMethodsAsync(staff, ct), await seller.GetPaymentChoicesAsync(staff, ct), await settings.GetAsync(WebShop.HoursToPay, ct), [.. problems],
            await gateway.FindNameAsync(ct), RuleResponse.From(sale.Rules),
            quote?.ArriveOn is { } day ? await dates.ForCarrierAsync(day, ct) : await dates.ForOrderAsync(query.Delivery ?? DeliveryMethod.Delivery, ct),
            (staff is not null || await settings.GetAsync(WebShop.Pickup, ct)) && await inventory.GetPlaceAsync(location.Value, ct) is var place ? new PickupPlace(place.Name, place.Address) : null,
            carriers.Count > 0, needsPlace, quote?.Carrier, isFree,
            hasTriedTooMuch ? RuleErrors.TooManyCodes.Message : sale.Rules.CouponProblem?.Message);

        bool IsSold(Guid id) => OnlineSeller.IsForSale(variants.Value[id], staff);
    }
}
