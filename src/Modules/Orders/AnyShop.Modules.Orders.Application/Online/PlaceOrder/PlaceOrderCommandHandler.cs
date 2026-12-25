using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.PlaceOrder;

internal sealed class PlaceOrderCommandHandler(
    IOrderRepository orders, IOnlineOrderRepository online, OnlineSeller seller, DeliveryQuotes quotes, DeliveryDates dates, ICatalog catalog, IInventory inventory, ISettings settings,
    IUnitOfWork unitOfWork, Currency currency, TimeProvider clock) : ICommandHandler<PlaceOrderCommand, SaveOutcome>
{
    /// <summary>More than a real customer needs, too few to lock up the stock.</summary>
    private const int MaxOpenOrders = 5;

    public async Task<Result<SaveOutcome>> HandleAsync(PlaceOrderCommand command, CancellationToken ct)
    {
        var contact = command.Contact!.Read(command.Delivery, new InputChecks());
        var tracking = TrackingToken.Hash(command.TrackingToken!);
        var fingerprint = RequestFingerprint.Of(new
        {
            Lines = command.Lines!.OrderBy(l => l.VariantId), command.Delivery, command.Payment, contact, tracking, command.ExpectedTotal,
        });
        if (await orders.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        var location = await seller.FindLocationAsync(ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var (delivery, payment) = (command.Delivery!.Value, command.Payment!.Value);
        if (!(await seller.GetDeliveryMethodsAsync(ct)).Contains(delivery))
        {
            return WebShopErrors.DeliveryNotOffered;
        }

        if (!(await seller.GetPaymentChoicesAsync(ct)).Contains(payment))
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
        if (await online.CountOpenAsync(phone, ct) >= MaxOpenOrders)
        {
            return WebShopErrors.TooManyOpen;
        }

        var variants = await catalog.LockVariantsAsync([.. command.Lines!.Select(l => l.VariantId)], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var lines = await seller.PriceAsync(location.Value, command.Lines!, variants.Value, ct);
        if (!lines.IsSuccess)
        {
            return lines.Error;
        }

        var allowed = ShopRules.Check(lines.Value.Rules, command.ConfirmedRules);
        if (!allowed.IsSuccess)
        {
            return allowed.Error;
        }

        var now = clock.GetUtcNow();
        var hoursToConfirm = payment == PaymentChoice.OnReceipt ? (double)await settings.GetAsync(WebShop.HoursToConfirm, ct) : 0;
        var goods = lines.Value.Lines.Sum(l => l.LineTotal);
        DeliveryQuote? quote = null;
        if (carriers.Count > 0)
        {
            // Written down when the customer looked at the total. Nobody asks a carrier while the products are locked.
            var box = await quotes.PackAsync(command.Lines!.Select(l => (variants.Value[l.VariantId], l.Quantity!.Value)), ct);
            if (await quotes.FindAsync(carriers, new Destination(contact.Ward!, contact.Province!), box, goods, ct) is not { } note)
            {
                return WebShopErrors.QuoteOver;
            }

            quote = note.Quote;
        }

        var fee = await seller.GetDeliveryFeeAsync(delivery, lines.Value, quote, ct);
        var days = quote?.ArriveOn is { } day ? await dates.ForCarrierAsync(day, ct) : await dates.ForOrderAsync(delivery, ct);
        var terms = new OnlineTerms(delivery, payment, fee,
            await settings.GetAsync(OrderSettings.PricesIncludeTax, ct),
            // Nobody can pay a free order, so it waits for nothing.
            goods + fee > 0 ? await seller.GetTimeToPayAsync(payment, ct) is { } time ? now + time : null : null,
            hoursToConfirm > 0 ? now.AddHours(hoursToConfirm) : null,
            (int)await settings.GetAsync(OrderSettings.ReturnDays, ct), tracking, days.From, days.Until, quote?.CarrierId);
        var order = Order.PlaceOnline(command.Id, await orders.NextNumberAsync("W", ct), location.Value, currency, lines.Value.Lines, terms, fingerprint, now);
        order.Remember(lines.Value.Rules.Applied);
        if (order.Total != command.ExpectedTotal)
        {
            return OrderErrors.TotalChanged(order.Total, command.ExpectedTotal!.Value, currency.Code);
        }

        orders.Add(order);
        online.Add(OrderContact.Create(order.Id, contact));
        await unitOfWork.SaveChangesAsync(ct);
        var reserved = await inventory.ReserveAsync(order.Id, order.LocationId,
            [.. order.Lines.Select(l => new StockLine(variants.Value[l.VariantId], l.Quantity, l.UnitCost, l.UnitId))], ct);
        return reserved.IsSuccess ? SaveOutcome.Created : reserved.Error;
    }
}
