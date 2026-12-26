using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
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
internal sealed partial class MarketplaceOrders(
    IReadDb db, IMarketplaceRepository marketplaces, IOrderRepository orders, IOnlineOrderRepository online, OnlineSeller seller, OnlineDesk desk, DeliveryReporter reporter, DeliveryDates dates, ICatalog catalog, IInventory inventory,
    ISettings settings, IUnitOfWork unitOfWork, Currency currency, TimeProvider clock, ILogger<MarketplaceOrders> logger)
{
    /// <summary>What marketplaces write instead of a part of the name or the number.</summary>
    private const string Hidden = "****";

    /// <summary>Writes down what the marketplace says about an order. Safe to repeat.</summary>
    public async Task HearAsync(MarketplaceShop shop, MarketOrder news, CancellationToken ct)
    {
        unitOfWork.Forget();
        try
        {
            var done = await unitOfWork.InTransactionAsync<bool>(KeyOf(shop.Id, news.Number), () => FollowAsync(shop, news, ct), ct);
            if (!done.IsSuccess)
            {
                await FailAsync(shop, news.Number, done.Error.Message, ct);
            }
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // Whatever is wrong with this order, the others go on.
            LogFailed(e, news.Number);
            unitOfWork.Forget();
            await FailAsync(shop, news.Number, "Something went wrong with it on this server. It is tried again, and the log of the server says more.", ct);
        }
    }

    /// <summary>Nothing of the last step is saved, so only the reason is. The step is tried again until it works.</summary>
    public Task FailAsync(MarketplaceShop shop, string number, string why, CancellationToken ct) => unitOfWork.InTransactionAsync<bool>(KeyOf(shop.Id, number), async () =>
    {
        if (await marketplaces.FindOrderAsync(shop.Id, number, ct) is not { } row)
        {
            marketplaces.Add(row = MarketplaceOrder.Create(shop.Id, number, clock.GetUtcNow()));
        }

        if (row.Status != MarketplaceOrderStatus.Closed)
        {
            row.Fail(why);
        }

        return true;
    }, ct);

    /// <summary>Everything about one order takes turns.</summary>
    public static string KeyOf(Guid shopId, string number) => $"marketplace-order:{shopId}:{number}";

    private async Task<Result<bool>> FollowAsync(MarketplaceShop shop, MarketOrder news, CancellationToken ct)
    {
        if (!await db.Query<MarketplaceShop>().AnyAsync(s => s.Id == shop.Id && s.RemovedAt == null, ct))
        {
            // Somebody disconnected it in the middle of this round.
            return true;
        }

        // Goods that left before this server heard of the order are gone all the same.
        var isOver = news.Stage == MarketStage.Cancelled && !news.WasSent;
        var row = await marketplaces.FindOrderAsync(shop.Id, news.Number, ct);
        if (row is { Status: MarketplaceOrderStatus.Closed } || news.Stage == MarketStage.NotYet)
        {
            return true;
        }

        if (row is null)
        {
            // What was bought before both shops knew each other was handled by hand. Marketplaces count in seconds.
            if (news.CreatedAt < shop.OrdersSince.AddSeconds(-1) || isOver)
            {
                return true;
            }

            marketplaces.Add(row = MarketplaceOrder.Create(shop.Id, news.Number, clock.GetUtcNow()));
        }

        if (row.Status == MarketplaceOrderStatus.Waiting)
        {
            if (isOver)
            {
                row.Close();
                return true;
            }

            var placed = await PlaceAsync(shop, row, news, ct);
            if (!placed.IsSuccess)
            {
                return placed.Error;
            }

            if (!placed.Value)
            {
                // Somebody said that nothing of it is sold here, so it is none of this shop's business.
                row.Close();
                return true;
            }

            row.Take(PiecesOf(news));
            await unitOfWork.SaveChangesAsync(ct);
        }

        var order = (await orders.LockAsync(row.Id, ct))!;
        if (order.Status == OrderStatus.Cancelled)
        {
            // The goods of a failed delivery are back, or somebody cancelled it here while the shop was disconnected.
            row.Close(news.Stage is MarketStage.Cancelled or MarketStage.ComesBack ? null : "This order was cancelled here, but not at the marketplace.");
            return true;
        }

        if (!isOver && PiecesOf(news) is > 0 and var left && left < row.Pieces)
        {
            row.Shrink(left, $"Customers took a part of this order back at the marketplace: {left} of {row.Pieces} pieces are left. Send only those. When it is done, take back the others on the page of the order, so the stock and the money are right again.");
        }

        var followed = news.Stage switch
        {
            MarketStage.Cancelled or MarketStage.ComesBack => await StopAsync(shop, row, order, news, isOver, ct),
            MarketStage.OnTheWay => await SendAsync(shop, row, order, news, ct),
            MarketStage.Done => await FinishAsync(shop, row, order, news, ct),
            _ => true,
        };
        if (followed.IsSuccess)
        {
            row.Work();
        }

        return followed;
    }

    private static int PiecesOf(MarketOrder news) => news.Lines.Sum(l => Math.Max(0, l.Quantity));

    /// <returns>False if nothing of it is sold here.</returns>
    private async Task<Result<bool>> PlaceAsync(MarketplaceShop shop, MarketplaceOrder row, MarketOrder news, CancellationToken ct)
    {
        if (news.Currency.Length > 0 && news.Currency != currency.Code)
        {
            return Error.Conflict("wrong_currency", $"This order is in {news.Currency}, and the shop calculates in {currency.Code}.");
        }

        if (news.Unclear is { } unclear)
        {
            return Error.Conflict("unclear_price", unclear);
        }

        if (await inventory.FindOnlineLocationAsync(ct) is not { } location)
        {
            return Error.Conflict("no_online_location", "Choose the location of the web shop first. Its stock is also the one for marketplaces.");
        }

        var listings = (await marketplaces.GetListingsAsync(shop.Id, [.. news.Lines.Select(l => l.ItemId).Distinct()], ct)).ToDictionary(l => (l.ItemId, l.ModelId));
        var bySku = await catalog.FindBySkusAsync([.. news.Lines.Select(l => l.Sku).OfType<string>().Distinct()], ct);
        var cart = new List<(CartLine Line, decimal Price)>();
        foreach (var line in news.Lines.Where(l => l.Quantity > 0))
        {
            var linked = listings.GetValueOrDefault((line.ItemId, line.ModelId));
            if (linked is { IsChosen: true, VariantId: null })
            {
                // Somebody else sells and packs it.
                continue;
            }

            // A listing that is newer than the last list is still found by its SKU.
            var variantId = linked is not null ? linked.VariantId : line.Sku is not null && bySku.TryGetValue(line.Sku, out var known) ? known : null;
            if (variantId is null)
            {
                return Error.Conflict("not_linked", $"Nobody has said yet which product \"{line.Title}\" is. Choose it on the page \"Marketplaces\".");
            }

            if (line.Total is not { } total)
            {
                cart.Add((new CartLine(variantId.Value, line.Quantity), line.Price));
                continue;
            }

            // Three pieces for 100,000: two cost 33,333, and one costs 33,334.
            var price = currency.Round(total / line.Quantity);
            var last = total - (price * (line.Quantity - 1));
            if (price != last && line.Quantity > 1 && last >= 0)
            {
                cart.Add((new CartLine(variantId.Value, line.Quantity - 1), price));
                cart.Add((new CartLine(variantId.Value, 1), last));
            }
            else
            {
                cart.Add((new CartLine(variantId.Value, line.Quantity), price));
            }
        }

        if (cart.Count == 0)
        {
            return false;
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
        return reserved.IsSuccess ? true : reserved.Error;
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
        if (order.IsOnTheWay && await FindShipmentAsync(order, ct) is { } shipment)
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

    /// <summary>Somebody may have sent it by hand while the marketplace was not connected.</summary>
    private async Task<Shipment?> FindShipmentAsync(Order order, CancellationToken ct) => (await online.GetShipmentsAsync(order.Id, ct)).FirstOrDefault(s => s.ClosedAt is null);

    private async Task<Result<bool>> StopAsync(MarketplaceShop shop, MarketplaceOrder row, Order order, MarketOrder news, bool isOver, CancellationToken ct)
    {
        var why = Clean(news.Reason, 150);
        if (isOver && order.FulfillmentStatus == FulfillmentStatus.Unfulfilled)
        {
            var cancelled = await desk.CancelAsync(order, why is null ? "Cancelled at the marketplace." : $"Cancelled at the marketplace: {why}", ct);
            if (!cancelled.IsSuccess)
            {
                return cancelled.Error;
            }

            row.Close();
            return true;
        }

        // The goods left, also if this server never heard that they did. So they are not on the shelf until somebody takes them in.
        var sent = await SendAsync(shop, row, order, news, ct);
        if (!sent.IsSuccess)
        {
            return sent;
        }

        await unitOfWork.SaveChangesAsync(ct);
        if (order.IsOnTheWay && await FindShipmentAsync(order, ct) is { Status: not ShipmentStatus.Failed } shipment)
        {
            // Somebody looks at the goods when they are back, as after every failed delivery (rule 6.8).
            var failed = await reporter.ReportAsync(order, shipment, DeliveryReport.Failed, why ?? "The customer sends it back.", collected: null, Actor.System, ct);
            if (!failed.IsSuccess)
            {
                return failed.Error;
            }

            row.Notice("The goods come back. Take them in on the page of the order when they are there.");
        }

        return true;
    }

    [LoggerMessage(LogLevel.Error, "The order {Number} of a marketplace failed and is tried again")]
    private partial void LogFailed(Exception e, string number);

    /// <summary>As people see it at the shipments, and where the money comes from.</summary>
    private static string NameOf(MarketplaceShop shop) => shop.Provider == MarketplaceKeys.TikTok ? "TikTok Shop" : "Shopee";

    private static string? Clean(string? text, int most) => string.IsNullOrWhiteSpace(text) ? null : text.Trim() is var clean && clean.Length > most ? clean[..most] : clean;
}
