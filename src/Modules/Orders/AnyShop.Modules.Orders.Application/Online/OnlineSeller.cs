using AnyShop.Modules.Orders.Application.Accounts;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>The steps that a cart and an online order have in common, so both show the same total (rule 1.3).</summary>
internal sealed class OnlineSeller(IInventory inventory, IPriceList prices, PriceGroups groups, AccountDesk accounts, ShopRules rules, ISettings settings, IWebShop shop, IPayoutAccount payout, IGatewayPayments gateway, ICurrentAccess access, Currency currency)
{
    /// <param name="staff">Set if somebody of the shop takes the order. That needs no open web shop.</param>
    public async Task<Result<Guid>> FindLocationAsync(StaffSale? staff, CancellationToken ct)
    {
        if (staff is null && !await shop.IsOpenAsync(ct))
        {
            return WebShopErrors.Closed;
        }

        if (await inventory.FindOnlineLocationAsync(ct) is not { } location)
        {
            return staff is null ? WebShopErrors.Closed : WebShopErrors.NoLocation;
        }

        // Somebody who works at another location cannot sell from this one.
        return staff is not null && await inventory.CheckLocationAsync(location, ct) is { IsSuccess: false } refused ? refused.Error : location;
    }

    /// <summary>The staff can also sell what is not in the web shop, but nothing that is archived.</summary>
    public static bool IsForSale(VariantInfo variant, StaffSale? staff) => !variant.IsArchived && !variant.IsIngredient && (variant.IsOnline || staff is not null);

    /// <summary>The limit keeps strangers from locking up the stock.</summary>
    public async Task<decimal> GetMostPiecesAsync(StaffSale? staff, CancellationToken ct) => staff is null ? await shop.GetMostPiecesAsync(ct) : Quantity.Max;

    /// <summary>What each product costs now, for everybody, or for the group of a customer whom somebody of the shop has seen (rule 2.18).</summary>
    public async Task<IReadOnlyDictionary<Guid, decimal>> GetPricesAsync(IReadOnlyList<CartLine> cart, IReadOnlyDictionary<Guid, VariantInfo> variants, StaffSale? staff, CancellationToken ct) =>
        await prices.GetAsync([.. cart.Select(l => new PricedQuantity(variants[l.VariantId], l.Quantity!.Value))], new PricePlace(LocationId: null, staff is null ? await groups.OfCustomerAsync(await accounts.FindCustomerIdAsync(ct), ct) : await groups.OfPhoneAsync(staff.PhoneKey, ct)), ct);

    /// <summary>Prices the products. For a real order, the variants must be locked.</summary>
    public async Task<Result<PricedSale>> PriceAsync(
        Guid locationId, IReadOnlyList<CartLine> cart, IReadOnlyDictionary<Guid, VariantInfo> variants, StaffSale? staff, CouponAsk? coupon, CancellationToken ct)
    {
        var most = await GetMostPiecesAsync(staff, ct);
        var now = await GetPricesAsync(cart, variants, staff, ct);
        foreach (var variant in cart.Select(l => variants[l.VariantId]))
        {
            if (!IsForSale(variant, staff))
            {
                return WebShopErrors.NotForSale(variant.Label);
            }

            // The same product can be in several lines, with and without a topping.
            if (cart.Where(l => l.VariantId == variant.Id).Sum(l => l.Quantity!.Value) > most)
            {
                return WebShopErrors.TooManyPieces(variant.Label, most);
            }
        }

        var items = await MakeItemsAsync(locationId, [.. cart.Select(l => (l, now[l.VariantId]))], variants, ct);
        return items.IsSuccess ? await PriceAsync(items.Value, variants, staff, coupon, ct) : items.Error;
    }

    /// <summary>What is sold, at these prices, with a piece for everything that has a serial number.</summary>
    public async Task<Result<IReadOnlyList<PricedItem>>> MakeItemsAsync(Guid locationId, IReadOnlyList<(CartLine Line, decimal Price)> cart, IReadOnlyDictionary<Guid, VariantInfo> variants, CancellationToken ct)
    {
        var items = new List<PricedItem>();
        var pieces = new Dictionary<Guid, Queue<UnitInfo>>();
        foreach (var (line, price) in cart)
        {
            var (variant, quantity) = (variants[line.VariantId], line.Quantity!.Value);
            var (item, unclear) = line.Choice.AddTo(new PricedItem(variant.Id, variant.ProductName, variant.Options, variant.Sku, null, null, quantity, price,
                variant.AverageCost, variant.TaxRate, null), variant);
            if (unclear is not null)
            {
                return unclear;
            }

            if (!variant.HasSerials)
            {
                items.Add(item);
                continue;
            }

            // Every piece is a line of its own, with its own cost (rule 4.2).
            if (!pieces.TryGetValue(variant.Id, out var units))
            {
                var all = cart.Where(l => l.Line.VariantId == variant.Id).Sum(l => l.Line.Quantity!.Value);
                var free = await inventory.FindFreeUnitsAsync(locationId, variant.Id, (int)all, ct);
                if (free.Count < all)
                {
                    return OrderErrors.NotEnough(variant.Label, free.Count);
                }

                pieces[variant.Id] = units = new(free);
            }

            for (var i = 0; i < quantity; i++)
            {
                var unit = units.Dequeue();
                items.Add(item with { UnitId = unit.Id, Serial = unit.Serial, Quantity = 1, UnitCost = unit.UnitCost });
            }
        }

        return items;
    }

    /// <summary>The same for a cart, which does not choose single pieces.</summary>
    public async Task<Result<PricedSale>> PriceAsync(IReadOnlyList<PricedItem> items, IReadOnlyDictionary<Guid, VariantInfo> variants, StaffSale? staff, CouponAsk? coupon, CancellationToken ct)
    {
        var (ruled, outcome) = await rules.ApplyAsync(items, variants, RulePlace.Web, coupon, ct);
        var lines = SalePricing.Price(ruled, staff?.Discount, new PricingRules(await settings.GetAsync(OrderSettings.PricesIncludeTax, ct),
            staff is null ? 0 : Math.Min(await settings.GetAsync(OrderSettings.MaxDiscountPercent, ct), access.Get().MaxDiscountPercent)), currency);
        if (!lines.IsSuccess)
        {
            return lines.Error;
        }

        var sale = new PricedSale(lines.Value, outcome);
        if (outcome.Coupon is null)
        {
            return sale;
        }

        var without = await PriceAsync(items, variants, staff, coupon: null, ct);
        return without.IsSuccess ? sale with { WithoutCode = without.Value } : without.Error;
    }

    /// <summary>
    /// A code must be worth something in the end. It is not if the delivery is free anyway, or if less for the goods means
    /// that the customer pays for the delivery again.
    /// </summary>
    /// <param name="isFeeKnown">False while the customer has not said where the goods go.</param>
    /// <returns>The same sale, or the one without the code and with the reason.</returns>
    public async Task<PricedSale> CheckCodeAsync(PricedSale sale, DeliveryMethod? delivery, DeliveryQuote? quote, bool isFeeKnown, CancellationToken ct)
    {
        if (sale is not { WithoutCode: { } without, Rules.Coupon: { } rule })
        {
            return sale;
        }

        var isWasted = isFeeKnown
            ? sale.Goods + await GetDeliveryFeeAsync(delivery, sale, quote, ct) >= without.Goods + await GetDeliveryFeeAsync(delivery, without, quote, ct)
            : rule.Then.Do == RuleAction.FreeDelivery && await IsDeliveryFreeAsync(without, ct);
        return isWasted ? without with { Rules = without.Rules with { CouponProblem = RuleErrors.CouponDoesNothing(rule) } } : sale;
    }

    /// <summary>Wherever it goes.</summary>
    public async Task<bool> IsDeliveryFreeAsync(PricedSale sale, CancellationToken ct) =>
        sale.Rules.HasFreeDelivery || (await settings.GetAsync(WebShop.FreeDeliveryFrom, ct) is > 0 and var freeFrom && sale.Lines.Sum(l => l.LineTotal) >= freeFrom);

    /// <param name="quote">What a carrier asks for it, if the shop is connected to one.</param>
    public async Task<decimal> GetDeliveryFeeAsync(DeliveryMethod? delivery, PricedSale sale, DeliveryQuote? quote, CancellationToken ct) =>
        delivery != DeliveryMethod.Delivery || await IsDeliveryFreeAsync(sale, ct) ? 0
            : quote is not null && await settings.GetAsync(WebShop.CarrierFee, ct) ? quote.Fee : await settings.GetAsync(WebShop.DeliveryFee, ct);

    public async Task<IReadOnlyList<DeliveryMethod>> GetDeliveryMethodsAsync(StaffSale? staff, CancellationToken ct) => staff is not null ? [DeliveryMethod.Delivery, DeliveryMethod.Pickup] :
    [
        .. await settings.GetAsync(WebShop.Delivery, ct) ? [DeliveryMethod.Delivery] : Array.Empty<DeliveryMethod>(),
        .. await settings.GetAsync(WebShop.Pickup, ct) ? [DeliveryMethod.Pickup] : Array.Empty<DeliveryMethod>(),
    ];

    /// <summary>What a customer can pay in advance instead of everything (rule 5.25).</summary>
    /// <returns>0 if the shop does not offer it.</returns>
    public async Task<decimal> GetDepositAsync(decimal total, CancellationToken ct) =>
        await settings.GetAsync(WebShop.Deposit, ct) is > 0 and var percent && currency.Round(total * percent / 100) is > 0 and var part && part < total ? part : 0;

    /// <returns>Null if the customer pays when the goods arrive.</returns>
    public async Task<TimeSpan?> GetTimeToPayAsync(PaymentChoice payment, bool hasDeposit, StaffSale? staff, CancellationToken ct) => payment switch
    {
        // The customer brings the deposit to the counter.
        PaymentChoice.OnReceipt when hasDeposit => TimeSpan.FromHours((double)await settings.GetAsync(WebShop.HoursToPay, ct)),
        // Whoever gets a link in a message does not read it at once. The short time is for somebody at the checkout.
        PaymentChoice.Online when staff is not null => TimeSpan.FromHours((double)await settings.GetAsync(WebShop.HoursToPay, ct)),
        PaymentChoice.BankTransfer => TimeSpan.FromHours((double)await settings.GetAsync(WebShop.HoursToPay, ct)),
        PaymentChoice.Online => TimeSpan.FromMinutes((double)await settings.GetAsync(WebShop.MinutesToPay, ct)),
        _ => null,
    };

    public async Task<IReadOnlyList<PaymentChoice>> GetPaymentChoicesAsync(StaffSale? staff, CancellationToken ct) =>
    [
        .. staff is not null || await settings.GetAsync(WebShop.PayOnReceipt, ct) ? [PaymentChoice.OnReceipt] : Array.Empty<PaymentChoice>(),
        .. (staff is not null || await settings.GetAsync(WebShop.PayByTransfer, ct)) && await payout.GetAsync(ct) is not null
            ? [PaymentChoice.BankTransfer] : Array.Empty<PaymentChoice>(),
        .. await settings.GetAsync(WebShop.PayOnline, ct) && await gateway.FindNameAsync(ct) is not null
            ? [PaymentChoice.Online] : Array.Empty<PaymentChoice>(),
    ];
}
