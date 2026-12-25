using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Accounting.Application.Money;
using AnyShop.Modules.Configuration.Application.Shop.GetShop;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Returns.QuoteReturn;
using AnyShop.Modules.Payments.Application.GiftCards;
using AnyShop.Modules.Payments.Application.Reports.GetMoneyReport;

namespace AnyShop.IntegrationTests.Payments;

/// <summary>Rule 6.10: a gift card is money that the shop owes until somebody spends it.</summary>
public sealed class GiftCardTests : IAsyncLifetime
{
    private const string Code = "7K3M-X9QP-2HTR-B4WD";
    private Shop _shop = null!;
    private Guid _book;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _book = await _shop.AddBookAsync(stock: 20);
        await _shop.SetAsync("uses-gift-cards", true);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_card_is_sold_and_spent_in_two_orders_and_the_shop_owes_it_until_then()
    {
        var before = (await _shop.GetShiftAsync()).Cash.Expected;
        var id = await SellCardAsync(Code, 200_000);
        // Money in the drawer, a debt, and no sale.
        Assert.Equal(before + 200_000, (await _shop.GetShiftAsync()).Cash.Expected);
        Assert.Equal(200_000, await OwedAsync());
        Assert.Equal(0, await _shop.CountAsync("orders"));

        // Nobody has to type it exactly.
        var order = (await PayAsync(80_000, (" 7k3m x9qp2htrb4wd", 80_000))).Read<OrderResponse>();
        Assert.Equal(("Paid", "GiftCard", "…B4WD"), (order.PaymentStatus, order.Payments.Single().Method, order.Payments.Single().Reference));
        Assert.Equal((120_000m, 120_000m), (await LeftAsync(Code), await OwedAsync()));

        // The rest of the card, and cash.
        var both = await _shop.PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 160_000, lines = new[] { new { variantId = _book, quantity = 2 } }, cashReceived = 50_000,
            giftCards = new[] { new { code = Code, amount = 120_000 } },
        });
        Assert.True(both.Status == HttpStatusCode.Created, both.Body);
        Assert.Equal((0m, 0m, before + 240_000), (await LeftAsync(Code), await OwedAsync(), (await _shop.GetShiftAsync()).Cash.Expected));
        Assert.Equal("gift_card_too_small", (await PayAsync(80_000, (Code, 80_000))).ErrorCode);
        Assert.Equal(["Spent", "Spent", "Sold"], (await HistoryAsync(id)).Moves.Select(m => m.Kind));

        var report = await _shop.GetAsync<MoneyReport>("/api/reports/money");
        Assert.Equal((240_000m, new GiftCardFigures(200_000, 200_000, 0)), (Assert.Single(report.Methods!).Received, report.GiftCards));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Otherwise a found card could be turned into cash by buying something and bringing it back.</summary>
    [Fact]
    public async Task What_a_card_paid_goes_back_to_it_also_after_an_exchange()
    {
        await SellCardAsync(Code, 100_000);
        var order = (await _shop.PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 160_000, lines = new[] { new { variantId = _book, quantity = 2 } }, giftCards = new[] { new { code = Code, amount = 100_000 } },
        })).Read<OrderResponse>();
        var cash = (await _shop.GetShiftAsync()).Cash.Expected;

        // The card first, and only then the cash.
        var quote = (await _shop.PostAsync("/api/returns/quote", new { orderId = order.Id, lines = Back(order, 1) })).Read<ReturnQuoteResponse>();
        Assert.Equal((80_000m, 80_000m, "B4WD"), (quote.Amount, Assert.Single(quote.ToGiftCards).Amount, quote.ToGiftCards[0].LastFour));
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);
        Assert.Equal((80_000m, cash), (await LeftAsync(Code), (await _shop.GetShiftAsync()).Cash.Expected));

        // The other one is exchanged for something cheaper twice, and that comes back.
        var cheap = await _shop.AddBookAsync(price: 50_000, stock: 9);
        var swapped = (await SwapAsync(order, cheap, -30_000)).Read<OrderResponse>();
        // 20,000 of the card were left in this order. They went into the new one, so the difference is cash.
        Assert.Equal((80_000m, cash - 30_000), (await LeftAsync(Code), (await _shop.GetShiftAsync()).Cash.Expected));
        swapped = (await SwapAsync(swapped, cheap, 0)).Read<OrderResponse>();
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(swapped, 1)).Status);
        Assert.Equal((100_000m, cash - 60_000), (await LeftAsync(Code), (await _shop.GetShiftAsync()).Cash.Expected));
        Assert.Equal(100_000, await OwedAsync());
        await _shop.CheckBooksAsync();
    }

    /// <summary>Whoever gets the money later in another way only gets what no card paid.</summary>
    [Fact]
    public async Task A_refund_for_later_leaves_out_what_the_card_paid()
    {
        await SellCardAsync(Code, 50_000);
        var order = (await PayAsync(80_000, (Code, 50_000))).Read<OrderResponse>();
        var later = await _shop.PostAsync("/api/returns", new { id = Guid.NewGuid(), orderId = order.Id, refundLater = true, lines = Back(order, 1) });
        Assert.True(later.Status == HttpStatusCode.Created, later.Body);
        Assert.Equal(50_000, await LeftAsync(Code));
        Task<Reply> AskAsync(decimal amount) => _shop.PostAsync("/api/refund-requests", new { id = Guid.NewGuid(), orderId = order.Id, amount, destination = "998877 at Bank" });
        Assert.NotEqual(HttpStatusCode.OK, (await AskAsync(80_000)).Status);
        Assert.Equal(HttpStatusCode.OK, (await AskAsync(30_000)).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>Otherwise one person alone invents a transfer, lets a card pay the other half, takes the goods back and keeps the cash.</summary>
    [Fact]
    public async Task A_card_does_not_hide_a_transfer_that_never_came()
    {
        await SellCardAsync(Code, 40_000);
        var cashier = (await _shop.AddStaffAsync([Permission.Sell, Permission.TakeTransfers, Permission.TakeReturns])).Client;
        var other = await _shop.AddBookAsync(stock: 9);
        var sold = await cashier.SendAsync(HttpMethod.Post, "/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 80_000, lines = new[] { new { variantId = _book, quantity = 1 } }, giftCards = new[] { new { code = Code, amount = 40_000 } }, transfer = new { amount = 40_000 },
        });
        var order = sold.Read<OrderResponse>();
        Task<Reply> BackAsync(OrderResponse o) => cashier.SendAsync(HttpMethod.Post, "/api/returns", new { id = Guid.NewGuid(), orderId = o.Id, lines = Back(o, 1) });
        Assert.Equal("own_transfer", (await BackAsync(order)).ErrorCode);
        // An exchange in between does not help.
        var swapped = await cashier.SendAsync(HttpMethod.Post, "/api/exchanges", new { id = Guid.NewGuid(), orderId = order.Id, expectedDifference = 0, lines = new[] { new { variantId = other, quantity = 1 } }, returnedLines = Back(order, 1) });
        Assert.True(swapped.Status == HttpStatusCode.Created, swapped.Body);
        Assert.Equal("own_transfer", (await BackAsync(swapped.Read<OrderResponse>())).ErrorCode);
        Assert.Equal(0, await LeftAsync(Code));
        await _shop.CheckBooksAsync();
    }

    /// <summary>A found card stays a card, however often somebody exchanges what they bought with it.</summary>
    [Fact]
    public async Task Many_exchanges_never_turn_a_card_into_cash()
    {
        await SellCardAsync(Code, 80_000);
        var order = (await PayAsync(80_000, (Code, 80_000))).Read<OrderResponse>();
        for (var i = 0; i < 22; i++)
        {
            order = (await SwapAsync(order, _book, 0)).Read<OrderResponse>();
        }

        var cash = (await _shop.GetShiftAsync()).Cash.Expected;
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);
        Assert.Equal((80_000m, cash), (await LeftAsync(Code), (await _shop.GetShiftAsync()).Cash.Expected));
    }

    [Fact]
    public async Task Two_tills_cannot_spend_the_same_money()
    {
        var id = await SellCardAsync(Code, 100_000);
        // Not the same book, or the tills already wait for each other there.
        var other = await _shop.AddBookAsync(stock: 1);
        Task<Reply> SellAsync(Guid variantId) => _shop.PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 80_000, lines = new[] { new { variantId, quantity = 1 } }, giftCards = new[] { new { code = Code, amount = 80_000 } },
        });
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM gift_cards WHERE id = '{id}' FOR UPDATE", () => SellAsync(_book), () => SellAsync(other));
        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Single(replies, r => r.ErrorCode == "gift_card_too_small");
        Assert.Equal(20_000, await LeftAsync(Code));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_lost_card_gets_a_new_code_and_a_mistake_is_paid_back()
    {
        const string New = "AAAA-BBBB-CCCC-DDDD";
        var id = await SellCardAsync(Code, 100_000);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/gift-cards/{id}/replace", new { code = New, reason = "Lost" })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/gift-cards/{id}/replace", new { code = New, reason = "Lost" })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await FindAsync(Code)).Status);
        Assert.Equal(100_000, await LeftAsync(New));

        var payout = new { payoutId = Guid.NewGuid(), locationId = _shop.LocationId, expectedAmount = 100_000, reason = "Wrong amount" };
        var cash = (await _shop.GetShiftAsync()).Cash.Expected;
        Assert.Equal(HttpStatusCode.Conflict, (await _shop.PostAsync($"/api/gift-cards/{id}/pay-out", payout with { expectedAmount = 1 })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/gift-cards/{id}/pay-out", payout)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/gift-cards/{id}/pay-out", payout)).Status);
        Assert.Equal((0m, cash - 100_000), (await LeftAsync(New), (await _shop.GetShiftAsync()).Cash.Expected));
        // Sent again after the drawer was closed, it is still the same one.
        await _shop.PostAsync($"/api/cash-shifts/{_shop.ShiftId}/close", new { countedCash = cash - 100_000 });
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/gift-cards/{id}/pay-out", payout)).Status);
        Assert.True((int)(await _shop.PostAsync("/api/cash-shifts", new { id = Guid.NewGuid(), locationId = _shop.LocationId, openingFloat = 500_000 })).Status < 300);
        Assert.Equal("gift_card_empty", (await _shop.PostAsync($"/api/gift-cards/{id}/pay-out", payout with { payoutId = Guid.NewGuid() })).ErrorCode);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task What_is_wrong_is_refused_and_not_everybody_may_do_everything()
    {
        var id = Guid.NewGuid();
        var body = new { id, locationId = _shop.LocationId, code = Code, amount = 100_000m, transfer = (decimal?)null };
        foreach (var wrong in new[] { body with { code = "123" }, body with { code = "7K3M-X9QP-2HTR-B4W0" }, body with { amount = 0 }, body with { amount = 0.5m }, body with { transfer = 100_001 }, body with { transfer = 0 } })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/gift-cards", wrong)).Status);
        }

        // Sent twice, it is one card. Another card needs another code.
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/gift-cards", body)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/gift-cards", body)).Status);
        Assert.Equal("request_id_reused", (await _shop.PostAsync("/api/gift-cards", body with { amount = 5 })).ErrorCode);
        Assert.Equal("code_taken", (await _shop.PostAsync("/api/gift-cards", body with { id = Guid.NewGuid() })).ErrorCode);
        // Nobody finds the code in the database.
        Assert.Equal(0, await _shop.CountAsync("gift_cards", $"row(gift_cards.*)::text ILIKE '%7K3MX9QP%'"));

        Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync(80_000, (Code, 90_000))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync(80_000, (Code, 40_000), ("7k3mx9qp2htrb4wd", 40_000))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await PayAsync(80_000, ("AAAA-BBBB-CCCC-DDDD", 80_000))).Status);

        var cashier = (await _shop.AddStaffAsync([Permission.Sell])).Client;
        Assert.Equal(HttpStatusCode.OK, (await cashier.SendAsync(HttpMethod.Post, "/api/gift-cards/find", new { code = Code })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.SendAsync(HttpMethod.Get, "/api/gift-cards")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.SendAsync(HttpMethod.Post, $"/api/gift-cards/{id}/replace", new { code = "AAAA-BBBB-CCCC-DDDD", reason = "x" })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.SendAsync(HttpMethod.Post, "/api/gift-cards", body with { id = Guid.NewGuid(), code = "AAAA-BBBB-CCCC-DDDD", transfer = 5_000 })).Status);

        // Turned off, nobody buys a new one, and everybody can spend an old one.
        await _shop.SetAsync("uses-gift-cards", false);
        // The pages stay, because customers still have money on cards.
        Assert.Equal((false, true), await _shop.GetAsync<ShopResponse>("/api/shop") is var info ? (info.SellsGiftCards, info.TakesGiftCards) : default);
        Assert.Equal("gift_cards_off", (await _shop.PostAsync("/api/gift-cards", body with { id = Guid.NewGuid(), code = "AAAA-BBBB-CCCC-DDDD" })).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(80_000, (Code, 80_000))).Status);
        var cards = await _shop.GetAsync<GiftCardsResponse>("/api/gift-cards?lastFour=b4wd&withMoney=true");
        Assert.Equal((20_000m, 20_000m, false), (cards.Owed, Assert.Single(cards.Cards).Balance, cards.HasMore));
    }

    /// <summary>A card that was paid by transfer is money in the bank and not in the drawer. The books are the same on both ways to read them.</summary>
    [Fact]
    public async Task The_books_show_where_the_money_of_a_card_is()
    {
        var sold = await _shop.PostAsync("/api/gift-cards", new { id = Guid.NewGuid(), locationId = _shop.LocationId, code = Code, amount = 300_000, transfer = 200_000, reference = "POS7" });
        Assert.True(sold.Status == HttpStatusCode.NoContent, sold.Body);
        await PayAsync(80_000, (Code, 80_000));
        // Whoever closes the drawer compares the transfer with the bank.
        Assert.Equal(200_000, (await _shop.GetShiftAsync()).Transfers);
        var money = await _shop.GetAsync<MoneyResponse>("/api/money");
        Assert.Equal(200_000, money.Balances.Single(b => b.Account == "Bank").Amount);
        Assert.DoesNotContain(money.Balances, b => b.Account == "GiftCards");
        Assert.Equal(220_000, money.Debts.Single(d => d.Kind == "ShopOwesGiftCards").Amount);
        Assert.Equal((await _shop.GetShiftAsync()).Cash.Expected, money.Balances.Single(b => b.Account == "Cash").Amount);
    }

    private static object[] Back(OrderResponse order, decimal quantity) => [new { orderLineId = order.Lines[0].Id, quantity, condition = "Resellable" }];

    private async Task<Guid> SellCardAsync(string code, decimal amount)
    {
        var id = Guid.NewGuid();
        var reply = await _shop.PostAsync("/api/gift-cards", new { id, locationId = _shop.LocationId, code, amount });
        Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
        return id;
    }

    private Task<Reply> PayAsync(decimal total, params (string Code, decimal Amount)[] cards) => _shop.PostAsync("/api/counter-sales", new
    {
        id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = total, lines = new[] { new { variantId = _book, quantity = 1 } }, giftCards = cards.Select(c => new { code = c.Code, amount = c.Amount }),
    });

    private async Task<Reply> SwapAsync(OrderResponse order, Guid variantId, decimal difference)
    {
        var reply = await _shop.PostAsync("/api/exchanges", new { id = Guid.NewGuid(), orderId = order.Id, expectedDifference = difference, lines = new[] { new { variantId, quantity = 1 } }, returnedLines = Back(order, 1) });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply;
    }

    private Task<Reply> FindAsync(string code) => _shop.PostAsync("/api/gift-cards/find", new { code });

    private async Task<decimal> LeftAsync(string code) => (await FindAsync(code)).Read<GiftCardResponse>().Balance;

    private async Task<decimal> OwedAsync() => (await _shop.GetAsync<GiftCardsResponse>("/api/gift-cards")).Owed;

    private Task<GiftCardHistoryResponse> HistoryAsync(Guid id) => _shop.GetAsync<GiftCardHistoryResponse>($"/api/gift-cards/{id}");
}
