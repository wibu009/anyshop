using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Application.Online.Messages;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>Makes an order that goes to a customer later, whoever wrote it down.</summary>
internal sealed class OrderPlacer(
    IOrderRepository orders, IOnlineOrderRepository online, OnlineSeller seller, DeliveryQuotes quotes, CouponGuesses guesses, DeliveryDates dates, ICatalog catalog, IInventory inventory, ISettings settings,
    ISecretBox secrets, IUnitOfWork unitOfWork, Currency currency, TimeProvider clock)
{
    /// <summary>More than a real customer needs, too few to lock up the stock.</summary>
    private const int MaxOpenOrders = 5;

    public async Task<Result<SaveOutcome>> PlaceAsync(OrderRequest request, CancellationToken ct)
    {
        if (await orders.FindAsync(request.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, request.Fingerprint);
        }

        if (request is { Staff.Discount: not null, DiscountReason: null } && await settings.GetAsync(OrderSettings.DiscountReasonRequired, ct))
        {
            return PricingErrors.ReasonRequired;
        }

        var location = await seller.FindLocationAsync(request.Staff, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var (contact, delivery, payment) = (request.Contact, request.Delivery, request.Payment);
        if (!(await seller.GetDeliveryMethodsAsync(request.Staff, ct)).Contains(delivery))
        {
            return WebShopErrors.DeliveryNotOffered;
        }

        var choices = await seller.GetPaymentChoicesAsync(request.Staff, ct);
        if (!choices.Contains(payment))
        {
            return WebShopErrors.PaymentNotOffered;
        }

        var carriers = delivery == DeliveryMethod.Delivery ? await quotes.GetCarriersAsync(ct) : [];
        if (carriers.Count > 0 && contact.Ward is null)
        {
            return WebShopErrors.NoPlace;
        }

        var phone = OrderContact.KeyOf(contact.Phone);
        await unitOfWork.LockAsync($"phone:{phone}", ct);
        if (request.Staff is null && await online.CountOpenAsync(phone, ct) >= MaxOpenOrders)
        {
            return WebShopErrors.TooManyOpen;
        }

        if (request.Visitor is { } visitor && !await guesses.MayTryAsync(visitor, request.Code, phone, ct))
        {
            return RuleErrors.TooManyCodes;
        }

        var variants = await catalog.LockVariantsAsync([.. request.Lines.Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var lines = await seller.PriceAsync(location.Value, request.Lines, variants.Value, request.Staff, CouponAsk.Of(request.Code, phone, isForReal: true), ct);
        if (!lines.IsSuccess)
        {
            return lines.Error;
        }

        var allowed = ShopRules.Check(lines.Value.Rules, request.ConfirmedRules);
        if (!allowed.IsSuccess)
        {
            return allowed.Error;
        }

        var now = clock.GetUtcNow();
        // Somebody of the shop knows about it already.
        var hoursToConfirm = payment == PaymentChoice.OnReceipt && request.Staff is null ? (double)await settings.GetAsync(WebShop.HoursToConfirm, ct) : 0;
        var goods = lines.Value.Lines.Sum(l => l.LineTotal);
        DeliveryQuote? quote = null;
        if (carriers.Count > 0)
        {
            // Written down when the customer looked at the total. Nobody asks a carrier while the products are locked.
            var box = await quotes.PackAsync(request.Lines.Select(l => (l.VariantId, l.Quantity!.Value)), variants.Value, ct);
            if (await quotes.FindAsync(carriers, new Destination(contact.Ward!, contact.Province!), box, goods, ct) is not { } note)
            {
                return WebShopErrors.QuoteOver;
            }

            quote = note.Quote;
        }

        if ((await seller.CheckCodeAsync(lines.Value, delivery, quote, isFeeKnown: true, ct)).Rules.CouponProblem is { } wasted)
        {
            return wasted;
        }

        var fee = await seller.GetDeliveryFeeAsync(delivery, lines.Value, quote, ct);
        var deposit = request.Deposit ?? 0;
        if (deposit > 0 && request.Staff is null && deposit != await seller.GetDepositAsync(goods + fee, ct))
        {
            return WebShopErrors.DepositChanged;
        }

        var days = quote?.ArriveOn is { } day ? await dates.ForCarrierAsync(day, ct) : await dates.ForOrderAsync(delivery, ct);
        var terms = new OnlineTerms(delivery, payment, fee,
            await settings.GetAsync(OrderSettings.PricesIncludeTax, ct),
            // Nobody can pay a free order, so it waits for nothing.
            goods + fee > 0 ? await seller.GetTimeToPayAsync(payment, deposit > 0, request.Staff, ct) is { } time ? now + time : null : null,
            hoursToConfirm > 0 ? now.AddHours(hoursToConfirm) : null,
            (int)await settings.GetAsync(OrderSettings.ReturnDays, ct), TrackingToken.Hash(request.TrackingToken), days.From, days.Until, quote?.CarrierId, request.Source,
            request.Staff?.Discount is null ? null : request.DiscountReason, contact.Email is not null,
            contact.Email is not null && secrets.IsReady ? secrets.Close(CustomerMessenger.Purpose, request.TrackingToken) : null, deposit);
        var order = Order.PlaceOnline(request.Id, await orders.NextNumberAsync("W", ct), location.Value, currency, lines.Value.Lines, terms, request.Actor, request.Fingerprint, now);
        order.Remember(lines.Value.Rules.Applied);
        order.BelongTo(request.AccountId);
        if (order.Total != request.ExpectedTotal)
        {
            return OrderErrors.TotalChanged(order.Total, request.ExpectedTotal, currency.Code);
        }

        if (deposit >= order.Total && deposit > 0)
        {
            return Error.InvalidField("deposit", "The deposit has to be less than the total.");
        }

        orders.Add(order);
        online.Add(OrderContact.Create(order.Id, contact));
        await unitOfWork.SaveChangesAsync(ct);
        var reserved = await inventory.ReserveAsync(order.Id, order.LocationId,
            // The parts of a bundle have to be there (rule 2.17), so they come first, and only what is sold alone can wait.
            [.. order.Lines.OrderByDescending(l => l.GetParts().Any()).SelectMany(l => Ingredients.GoodsOf(l, l.Quantity, variants.Value).Select(g => l.GetParts().Any() ? g : g with { Beyond = g.Variant.PreorderMost }))], ct);
        if (!reserved.IsSuccess)
        {
            return reserved.Error;
        }

        if (reserved.Value.Max(id => variants.Value[id].ExpectedOn) is { } goodsCome)
        {
            // Somebody else took the last ones since the customer looked.
            if (!(request.WaitsFor >= goodsCome))
            {
                return WebShopErrors.GoodsNotThere;
            }

            if (request.Staff is null && order.InAdvance == 0 && await seller.GetDepositAsync(order.Total, ct) > 0 && choices.Any(c => c != PaymentChoice.OnReceipt))
            {
                return WebShopErrors.NeedsDeposit;
            }

            order.WaitFor(goodsCome);
            var later = quote?.ArriveOn is { } arrival ? await dates.ForCarrierAsync(arrival, ct, goodsCome) : await dates.ForOrderAsync(delivery, ct, goodsCome);
            order.Expect(later.From, later.Until);
        }

        return SaveOutcome.Created;
    }
}

/// <param name="Deposit">What the customer pays in advance, if it is not everything.</param>
/// <param name="WaitsFor">The last day that the customer saw for goods that are not there yet. Empty if everything was there.</param>
/// <param name="AccountId">Whoever is signed in.</param>
/// <param name="Visitor">The network of a customer, who can only try some codes.</param>
/// <param name="Staff">Empty if the customer orders without help.</param>
internal sealed record OrderRequest(
    Guid Id, IReadOnlyList<CartLine> Lines, DeliveryMethod Delivery, PaymentChoice Payment, ContactDetails Contact, string TrackingToken, decimal ExpectedTotal,
    IReadOnlyCollection<ConfirmedRule>? ConfirmedRules, string Fingerprint, Actor Actor, OrderSource Source = OrderSource.Web, StaffSale? Staff = null, string? DiscountReason = null, string? Code = null, string? Visitor = null, decimal? Deposit = null, DateOnly? WaitsFor = null, Guid? AccountId = null);
