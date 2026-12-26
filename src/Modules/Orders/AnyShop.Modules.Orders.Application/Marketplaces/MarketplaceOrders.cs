using System.Security.Cryptography;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Online.ReportDelivery;
using AnyShop.Modules.Orders.Domain.Marketplaces;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Marketplaces;

/// <summary>
/// Makes an order of the shop from one at a marketplace, and follows it until the end (rule 5.27). The marketplace decides what
/// it costs and how far it is, because the customer agreed to that there.
/// </summary>
internal sealed class MarketplaceOrders(
    IMarketplaceRepository marketplaces, IOrderRepository orders, IOnlineOrderRepository online, OnlineSeller seller, OnlineDesk desk, DeliveryReporter reporter, DeliveryDates dates, ICatalog catalog, IInventory inventory,
    ISettings settings, IUnitOfWork unitOfWork, Currency currency, TimeProvider clock)
{
    /// <summary>What marketplaces write instead of a part of the name or the number.</summary>
    private const string Hidden = "****";

    /// <summary>Writes down what the marketplace says about an order. Safe to repeat.</summary>
    public async Task HearAsync(MarketplaceShop shop, MarketOrder news, CancellationToken ct)
    {
        var done = await unitOfWork.InTransactionAsync<bool>($"marketplace-order:{shop.Id}:{news.Number}", () => FollowAsync(shop, news, ct), ct);
        if (!done.IsSuccess)
        {
            // Nothing of the try above is saved, so only the reason is.
            await unitOfWork.InTransactionAsync<bool>($"marketplace-order:{shop.Id}:{news.Number}", async () =>
            {
                if (await marketplaces.FindOrderAsync(shop.Id, news.Number, ct) is not { } row)
                {
                    marketplaces.Add(row = MarketplaceOrder.Create(shop.Id, news.Number, clock.GetUtcNow()));
                }

                row.Notice(done.Error.Message);
                return true;
            }, ct);
        }
    }

    private async Task<Result<bool>> FollowAsync(MarketplaceShop shop, MarketOrder news, CancellationToken ct)
    {
        var row = await marketplaces.FindOrderAsync(shop.Id, news.Number, ct);
        if (row is { Status: MarketplaceOrderStatus.Closed } || news.Stage == MarketStage.NotYet)
        {
            return true;
        }

        if (row is null)
        {
            // What was bought before both shops knew each other was handled by hand. Marketplaces count in seconds.
            if (news.CreatedAt < shop.CreatedAt.AddSeconds(-1) || news.Stage is MarketStage.Cancelled or MarketStage.ComesBack)
            {
                return true;
            }

            marketplaces.Add(row = MarketplaceOrder.Create(shop.Id, news.Number, clock.GetUtcNow()));
        }

        if (row.Status == MarketplaceOrderStatus.Waiting)
        {
            if (news.Stage is MarketStage.Cancelled or MarketStage.ComesBack)
            {
                row.Close();
                return true;
            }

            var placed = await PlaceAsync(shop, row, news, ct);
            if (!placed.IsSuccess)
            {
                return placed.Error;
            }

            row.Take();
            await unitOfWork.SaveChangesAsync(ct);
        }

        var order = (await orders.LockAsync(row.Id, ct))!;
        if (order.Status == OrderStatus.Cancelled)
        {
            // The goods of a failed delivery are back, or somebody cancelled it here while the shop was disconnected.
            row.Close(news.Stage is MarketStage.Cancelled or MarketStage.ComesBack ? null : "This order was cancelled here, but not at the marketplace.");
            return true;
        }

        return news.Stage switch
        {
            MarketStage.Cancelled or MarketStage.ComesBack => await StopAsync(row, order, news, ct),
            MarketStage.OnTheWay => await SendAsync(shop, row, order, news, ct),
            MarketStage.Done => await FinishAsync(shop, row, order, news, ct),
            _ => true,
        };
    }

    private async Task<Result> PlaceAsync(MarketplaceShop shop, MarketplaceOrder row, MarketOrder news, CancellationToken ct)
    {
        if (news.Currency.Length > 0 && news.Currency != currency.Code)
        {
            return Error.Conflict("wrong_currency", $"This order is in {news.Currency}, and the shop calculates in {currency.Code}.");
        }

        if (await inventory.FindOnlineLocationAsync(ct) is not { } location)
        {
            return Error.Conflict("no_online_location", "Choose the location of the web shop first. Its stock is also the one for marketplaces.");
        }

        var listings = (await marketplaces.GetListingsAsync(shop.Id, ct)).ToDictionary(l => (l.ItemId, l.ModelId), l => l.VariantId);
        var bySku = await catalog.FindBySkusAsync([.. news.Lines.Select(l => l.Sku).OfType<string>().Distinct()], ct);
        var cart = new List<(CartLine Line, decimal Price)>();
        foreach (var line in news.Lines.Where(l => l.Quantity > 0))
        {
            // A listing that is newer than the last list is still found by its SKU.
            var variantId = listings.TryGetValue((line.ItemId, line.ModelId), out var linked) ? linked : line.Sku is not null && bySku.TryGetValue(line.Sku, out var known) ? known : null;
            if (variantId is null)
            {
                return Error.Conflict("not_linked", $"Nobody has said yet which product \"{line.Title}\" is. Choose it on the page \"Marketplaces\".");
            }

            cart.Add((new CartLine(variantId.Value, line.Quantity), line.Price));
        }

        if (cart.Count == 0)
        {
            return Error.Conflict("nothing_left", "Nothing is left in this order.");
        }

        var variants = await catalog.LockVariantsAsync([.. cart.Select(l => l.Line.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var items = await seller.MakeItemsAsync(location, cart, variants.Value, ct);
        if (!items.IsSuccess)
        {
            return items.Error;
        }

        // The rules of this shop do not count, because the customer has bought it already. Prices there always contain the tax.
        var lines = SalePricing.Price(items.Value, orderDiscount: null, new PricingRules(PricesIncludeTax: true, MaxDiscountPercent: 0), currency);
        if (!lines.IsSuccess)
        {
            return lines.Error;
        }

        var days = await dates.ForOrderAsync(DeliveryMethod.Delivery, ct);
        // The marketplace keeps the money until the customer has the goods, so it is like a carrier that collects it.
        var terms = new OnlineTerms(DeliveryMethod.Delivery, PaymentChoice.OnReceipt, DeliveryFee: 0, PricesIncludeTax: true, PayBefore: null, ConfirmBefore: null, (int)await settings.GetAsync(OrderSettings.ReturnDays, ct),
            TrackingToken.Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))), days.From, days.Until, Source: MarketplaceAccounts.SourceOf(shop.Provider));
        var order = Order.PlaceOnline(row.Id, await orders.NextNumberAsync("W", ct), location, currency, lines.Value, terms, Actor.System, $"{shop.Provider} {news.Number}", clock.GetUtcNow());
        orders.Add(order);
        online.Add(OrderContact.Create(order.Id, new ContactDetails(Clean(news.BuyerName, 100) ?? Hidden, Clean(news.Phone, 20) ?? Hidden, null, Clean(news.Address, 500), Clean(news.Note, 500))));
        await unitOfWork.SaveChangesAsync(ct);
        var reserved = await inventory.ReserveAsync(order.Id, location, [.. order.Lines.SelectMany(l => Ingredients.GoodsOf(l, l.Quantity, variants.Value))], ct);
        return reserved.IsSuccess ? Result.Success : reserved.Error;
    }

    /// <summary>The carrier of the marketplace has the goods.</summary>
    private async Task<Result<bool>> SendAsync(MarketplaceShop shop, MarketplaceOrder row, Order order, MarketOrder news, CancellationToken ct)
    {
        if (order.FulfillmentStatus != FulfillmentStatus.Unfulfilled)
        {
            return true;
        }

        var due = await desk.GetDueAsync(order, ct);
        var left = order.HandToCarrier(due);
        if (!left.IsSuccess)
        {
            return left.Error;
        }

        var taken = await desk.TakeOutAsync(order, ct, Actor.System, clock.GetUtcNow());
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        online.Add(Shipment.Send(row.Id, order.Id, NameOf(shop), Clean(news.TrackingCode, 100), due, Actor.System, clock.GetUtcNow()));
        var days = await dates.ForShipmentAsync(isOwn: false, ct);
        order.Expect(days.From, days.Until);
        row.Notice(null);
        return true;
    }

    /// <summary>The customer has the goods and keeps them, so the marketplace owes the money to the shop.</summary>
    private async Task<Result<bool>> FinishAsync(MarketplaceShop shop, MarketplaceOrder row, Order order, MarketOrder news, CancellationToken ct)
    {
        var sent = await SendAsync(shop, row, order, news, ct);
        if (!sent.IsSuccess)
        {
            return sent;
        }

        await unitOfWork.SaveChangesAsync(ct);
        if (order.IsOnTheWay && await online.FindShipmentAsync(row.Id, ct) is { ClosedAt: null } shipment)
        {
            if (shipment.Status == ShipmentStatus.Failed)
            {
                shipment.TryAgain();
            }

            var delivered = await reporter.ReportAsync(order, shipment, DeliveryReport.Delivered, "", collected: null, Actor.System, ct);
            if (!delivered.IsSuccess)
            {
                return delivered.Error;
            }
        }

        row.Close();
        return true;
    }

    private async Task<Result<bool>> StopAsync(MarketplaceOrder row, Order order, MarketOrder news, CancellationToken ct)
    {
        var why = Clean(news.Reason, 150);
        if (order.FulfillmentStatus == FulfillmentStatus.Unfulfilled)
        {
            var cancelled = await desk.CancelAsync(order, why is null ? "Cancelled at the marketplace." : $"Cancelled at the marketplace: {why}", ct);
            if (!cancelled.IsSuccess)
            {
                return cancelled.Error;
            }

            row.Close();
            return true;
        }

        if (order.IsOnTheWay && await online.FindShipmentAsync(row.Id, ct) is { ClosedAt: null, Status: not ShipmentStatus.Failed } shipment)
        {
            // Somebody looks at the goods when they are back, as after every failed delivery (rule 6.8).
            var failed = await reporter.ReportAsync(order, shipment, DeliveryReport.Failed, why ?? "The customer sends it back.", collected: null, Actor.System, ct);
            if (!failed.IsSuccess)
            {
                return failed.Error;
            }
        }

        row.Notice("The goods come back. Take them in on the page of the order when they are there.");
        return true;
    }

    /// <summary>As people see it at the shipments, and where the money comes from.</summary>
    private static string NameOf(MarketplaceShop shop) => shop.Provider == MarketplaceKeys.TikTok ? "TikTok Shop" : "Shopee";

    private static string? Clean(string? text, int most) => string.IsNullOrWhiteSpace(text) ? null : text.Trim() is var clean && clean.Length > most ? clean[..most] : clean;
}
