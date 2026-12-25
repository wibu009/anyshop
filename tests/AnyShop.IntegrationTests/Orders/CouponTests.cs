using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Orders.GetOrders;
using AnyShop.Modules.Orders.Application.Rules.GetRules;
using AnyShop.Modules.Orders.Application.Rules.TryRule;
using static AnyShop.IntegrationTests.Abstractions.WebShopClient;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Rules that need a code (rule 2.12).</summary>
public sealed class CouponTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _book;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        await _shop.OpenWebShopAsync(withBankAccount: false);
        _book = await _shop.AddBookAsync(price: 100_000, stock: 50);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_code_makes_an_order_cheaper_everywhere_and_only_for_whoever_has_it()
    {
        await PublishAsync(new { name = "Summer", code = "SUMMER10", then = new { @do = "percent", percent = 10 } });
        Assert.Equal((100_000m, 0), await QuoteAsync(null) is var plain ? (plain.Total, plain.Rules.Count) : default);
        var quote = await QuoteAsync(" summer10 ");
        Assert.Equal((90_000m, "SUMMER10", null), (quote.Total, Assert.Single(quote.Rules).Code, quote.CodeProblem));

        Assert.Equal(HttpStatusCode.Created, (await SellAsync(90_000, "summer10")).Status);
        // The same price without the code is a mistake.
        Assert.Equal("total_changed", (await SellAsync(90_000, null)).ErrorCode);
        Assert.Equal(90_000, (await CartAsync("SUMMER10")).Total);
        Assert.Equal(HttpStatusCode.Created, (await PlaceAsync(90_000, "SUMMER10")).Status);
        var written = await _shop.PostAsync("/api/online-orders", Body(90_000, "SUMMER10", source: "Zalo"));
        Assert.True(written.Status == HttpStatusCode.Created, written.Body);

        var rule = Assert.Single(await _shop.GetAsync<List<ShopRuleResponse>>("/api/rules"));
        Assert.Equal((3, "Everywhere, with the code SUMMER10: 10% off everything."), (rule.Uses, rule.Sentence));
        // A till without a connection cannot count, so it does not know it.
        await _shop.Owner.ConfirmAsync();
        var order = (await _shop.GetAsync<List<OrderSummaryResponse>>("/api/orders"))[0];
        Assert.Equal("SUMMER10", Assert.Single((await _shop.GetAsync<OrderResponse>($"/api/orders/{order.Id}")).Rules).Code);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_code_that_does_nothing_says_why_and_is_never_wasted()
    {
        await _shop.Owner.PublishAsync(
            new Change("rules", "big", new { name = "Big", code = "BIG", @if = new[] { new { what = "amount", atLeast = 300_000 } }, then = new { @do = "percent", percent = 50 } }),
            new Change("rules", "web", new { name = "Web", code = "WEB-ONLY", where = "web", then = new { @do = "percent", percent = 10 } }),
            new Change("rules", "small", new { name = "Small", code = "SMALL", alone = true, then = new { @do = "percent", percent = 1 } }),
            new Change("rules", "all", new { name = "For all", then = new { @do = "percent", percent = 5 } }));
        foreach (var (code, error) in new[] { ("NOTHING", "coupon_unknown"), ("ü!", "coupon_unknown"), ("BIG", "coupon_does_nothing"), ("WEB-ONLY", "coupon_not_now"), ("SMALL", "coupon_does_nothing") })
        {
            var quote = await QuoteAsync(code);
            // The price of everybody still counts.
            Assert.Equal(95_000, quote.Total);
            Assert.NotNull(quote.CodeProblem);
            Assert.Equal(error, (await SellAsync(95_000, code)).ErrorCode);
        }

        Assert.Equal(HttpStatusCode.Created, (await SellAsync(95_000, "  ")).Status);
        Assert.Equal(1, await _shop.CountAsync("orders"));
    }

    [Fact]
    public async Task The_last_use_of_a_code_goes_to_one_order()
    {
        await PublishAsync(new { name = "Two", code = "TWO", uses = 2, then = new { @do = "amount", amount = 20_000 } });
        Assert.Equal(HttpStatusCode.Created, (await SellAsync(80_000, "TWO")).Status);
        var other = await _shop.AddBookAsync(price: 100_000, stock: 9);
        // Different products, so only the code itself is in the way.
        var replies = await _shop.Database.OverlapAsync("SELECT pg_advisory_xact_lock(hashtextextended('coupon:TWO', 0))",
            () => SellAsync(80_000, "TWO"), () => SellAsync(80_000, "TWO", variant: other),
            () => PlaceAsync(80_000, "TWO"), () => PlaceAsync(80_000, "TWO", variant: other));
        var winner = Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.All(replies.Where(r => r != winner), r => Assert.Equal("coupon_used_up", r.ErrorCode));
        Assert.NotNull((await CartAsync("TWO")).CodeProblem);

    }

    [Fact]
    public async Task A_cancelled_order_gives_its_use_back()
    {
        await PublishAsync(new { name = "Once", code = "ONCE", uses = 1, then = new { @do = "percent", percent = 10 } });
        var id = Guid.NewGuid();
        var first = await _shop.PostAsync("/api/online-orders", Body(90_000, "ONCE", source: "Phone", id: id));
        Assert.True(first.Status == HttpStatusCode.Created, first.Body);
        Assert.Equal("coupon_used_up", (await PlaceAsync(90_000, "ONCE")).ErrorCode);
        await _shop.PostAsync($"/api/online-orders/{id}/cancel", new { reason = "Test" });
        Assert.Equal(HttpStatusCode.Created, (await PlaceAsync(90_000, "ONCE")).Status);
    }

    [Fact]
    public async Task One_customer_is_one_phone_number_at_the_counter_and_in_the_web_shop()
    {
        await PublishAsync(new { name = "Welcome", code = "WELCOME", usesPerCustomer = 1, then = new { @do = "percent", percent = 10 } });
        Assert.Equal("coupon_needs_customer", (await SellAsync(90_000, "WELCOME")).ErrorCode);
        var lan = Guid.NewGuid();
        var added = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/customers/{lan}", new { name = "Lan", phone = "0912 345 678" });
        Assert.True((int)added.Status < 300, added.Body);
        Assert.Equal(HttpStatusCode.Created, (await SellAsync(90_000, "WELCOME", customer: lan)).Status);
        Assert.Equal("coupon_used_by_customer", (await SellAsync(90_000, "WELCOME", customer: lan)).ErrorCode);
        // A visitor has not said who they are, so the cart shows the price, and the order knows better.
        Assert.Equal((90_000m, null), await CartAsync("WELCOME") is var cart ? (cart.Total, cart.CodeProblem) : default);
        Assert.Equal("coupon_used_by_customer", (await PlaceAsync(90_000, "WELCOME", phone: "+84912345678")).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await PlaceAsync(90_000, "WELCOME", phone: "0987654321")).Status);
        Assert.Equal("coupon_used_by_customer", (await PlaceAsync(90_000, "WELCOME", phone: "0987654321")).ErrorCode);
    }

    [Fact]
    public async Task Two_orders_of_one_phone_number_do_not_share_its_only_use()
    {
        await PublishAsync(new { name = "Welcome", code = "WELCOME", usesPerCustomer = 1, then = new { @do = "percent", percent = 10 } });
        var other = await _shop.AddBookAsync(price: 100_000, stock: 9);
        var replies = await _shop.Database.OverlapAsync("SELECT pg_advisory_xact_lock(hashtextextended('phone:912345678', 0))",
            () => PlaceAsync(90_000, "WELCOME", phone: "0912345678"), () => PlaceAsync(90_000, "WELCOME", phone: "+84 912 345 678", variant: other));
        Assert.Equal("coupon_used_by_customer", Assert.Single(replies, r => r.Status != HttpStatusCode.Created).ErrorCode);
    }

    [Fact]
    public async Task A_code_that_is_worth_nothing_in_the_end_is_not_used_up()
    {
        await _shop.SetAsync("web-delivery-fee", 30_000);
        await _shop.Owner.PublishAsync(
            new Change("rules", "free", new { name = "Free", code = "FREESHIP", uses = 1, where = "web", then = new { @do = "freeDelivery" } }),
            new Change("rules", "less", new { name = "Less", code = "LESS5", where = "web", then = new { @do = "percent", percent = 5 } }));
        // Nobody brings it, so there is nothing to save.
        Assert.NotNull((await CartAsync("FREESHIP")).CodeProblem);
        Assert.Equal("coupon_does_nothing", (await PlaceAsync(100_000, "FREESHIP")).ErrorCode);
        // Before the customer says how they want it, the code can still be right.
        Assert.Null((await CartAsync("FREESHIP", delivery: null)).CodeProblem);
        Assert.Equal((100_000m, null), await CartAsync("FREESHIP", "Delivery") is var free ? (free.Total, free.CodeProblem) : default);

        // Without the code, the delivery is free. With it, the customer would pay for the delivery again.
        await _shop.SetAsync("web-free-delivery-from", 100_000);
        Assert.Equal(100_000, await CartAsync("LESS5", "Delivery") is { CodeProblem: not null } less ? less.Total : 0);
        Assert.Equal(95_000, (await CartAsync("LESS5")).Total);
        Assert.NotNull((await CartAsync("FREESHIP", "Delivery")).CodeProblem);
        Assert.Equal(0, await _shop.CountAsync("order_rules"));
    }

    [Fact]
    public async Task A_till_without_a_connection_and_the_trial_of_another_rule_know_no_codes()
    {
        await PublishAsync(new { name = "Half", code = "HALF", alone = true, then = new { @do = "percent", percent = 50 } });
        await _shop.SellOkAsync(_book, total: 100_000);
        var trial = (await _shop.PostAsync("/api/rules/try", new { name = "Ten", then = new { @do = "percent", percent = 10 } })).Read<RuleTrial>();
        Assert.Equal((1, 10_000m), (trial.Hits, trial.Discount));
        var till = Guid.NewGuid();
        await _shop.Owner.ConfirmAsync();
        var allowed = await _shop.PostAsync("/api/offline-tills", new { id = till, name = "Till", locationId = _shop.LocationId });
        Assert.True((int)allowed.Status < 300, allowed.Body);
        Assert.DoesNotContain("HALF", (await _shop.Owner.SendAsync(HttpMethod.Get, $"/api/offline-tills/{till}/price-list")).Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_repeated_order_is_answered_and_a_return_keeps_the_use()
    {
        await PublishAsync(new { name = "Once", code = "ONCE", uses = 1, then = new { @do = "percent", percent = 10 } });
        await _shop.SetAsync("return-days", 7);
        var id = Guid.NewGuid();
        object body = new { id, locationId = _shop.LocationId, expectedTotal = 90_000, lines = new[] { new { variantId = _book, quantity = 1 } }, code = "ONCE" };
        var first = await _shop.PostAsync("/api/counter-sales", body);
        Assert.Equal(HttpStatusCode.Created, first.Status);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync("/api/counter-sales", body)).Status);
        await _shop.ReturnAsync(Guid.NewGuid(), first.Read<OrderResponse>());
        Assert.Equal("coupon_used_up", (await SellAsync(90_000, "ONCE")).ErrorCode);

        // The same code in another rule later begins with its old uses, and whoever publishes it reads that.
        var draft = await _shop.PostAsync("/api/configuration/drafts",
            new { title = "Again", changes = new object[] { new { section = "rules", key = "again", value = new { name = "Again", code = "ONCE", uses = 5, then = new { @do = "percent", percent = 5 } } }, new { section = "rules", key = "coupon", value = (object?)null } } });
        Assert.Contains("used 1 times before", draft.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Strangers_cannot_try_codes_until_one_works()
    {
        await PublishAsync(new { name = "Secret", code = "SECRET", then = new { @do = "percent", percent = 90 } });
        for (var i = 0; i < 20; i++)
        {
            Assert.Contains("no such code", (await CartAsync($"GUESS{i}")).CodeProblem, StringComparison.Ordinal);
        }

        // Now even the right one says nothing, and the cart still has its price.
        Assert.Equal((100_000m, "You tried many codes. Try again in ten minutes."), await CartAsync("SECRET") is var cart ? (cart.Total, cart.CodeProblem) : default);
        Assert.Contains("no such code", (await CartAsync("GUESS1")).CodeProblem, StringComparison.Ordinal);
        Assert.Equal("too_many_codes", (await PlaceAsync(1, "SECRET")).ErrorCode);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(11));
        Assert.Equal(10_000, (await CartAsync("SECRET")).Total);
        // Whoever has the code can take their time, whatever others in the same network try.
        for (var i = 0; i < 25; i++)
        {
            await CartAsync($"AGAIN{i}");
        }

        Assert.Equal(10_000, (await CartAsync("SECRET")).Total);
    }

    [Theory]
    [InlineData("""{"name":"x","code":"A","then":{"do":"percent","percent":10}}""", "3 to 30 letters")]
    [InlineData("""{"name":"x","code":"TẾT","then":{"do":"percent","percent":10}}""", "3 to 30 letters")]
    [InlineData("""{"name":"x","uses":5,"then":{"do":"percent","percent":10}}""", "Only a code has a limit")]
    [InlineData("""{"name":"x","code":"ABC","uses":0,"then":{"do":"percent","percent":10}}""", "at least once")]
    [InlineData("""{"name":"x","code":"ABC","then":{"do":"remind","text":"Hi"}}""", "cheaper or free")]
    [InlineData("""{"name":"x","code":"ABC","then":{"do":"freeDelivery"}}""", "only counts in the web shop")]
    [InlineData("""{"name":"x","code":"taken","then":{"do":"percent","percent":10}}""", "has this code already")]
    public async Task A_code_that_makes_no_sense_never_counts(string rule, string message)
    {
        await _shop.Owner.PublishAsync(new Change("rules", "a", new { name = "Taken", code = "TAKEN", then = new { @do = "percent", percent = 5 } }));
        var draft = await _shop.PostAsync("/api/configuration/drafts",
            new { title = "Rule", changes = new[] { new { section = "rules", key = "x", value = System.Text.Json.Nodes.JsonNode.Parse(rule) } } });
        Assert.Contains(message, string.Join(" ", draft.Read<DraftResponse>().Problems.Select(p => p.Message)), StringComparison.Ordinal);
    }

    private Task PublishAsync(object rule) => _shop.Owner.PublishAsync(new Change("rules", "coupon", rule));

    private async Task<QuoteResponse> QuoteAsync(string? code)
    {
        var reply = await _shop.PostAsync("/api/counter-sales/quote", new { locationId = _shop.LocationId, lines = new[] { new { variantId = _book, quantity = 1 } }, code });
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        return reply.Read<QuoteResponse>();
    }

    private async Task<CartResponse> CartAsync(string? code, string? delivery = "Pickup")
    {
        var reply = await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/cart", new { lines = new[] { new { variantId = _book, quantity = 1 } }, delivery, code });
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        return reply.Read<CartResponse>();
    }

    private Task<Reply> SellAsync(decimal expectedTotal, string? code, Guid? customer = null, Guid? variant = null) => _shop.PostAsync("/api/counter-sales", new
    {
        id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal, lines = new[] { new { variantId = variant ?? _book, quantity = 1 } }, code, customerId = customer,
    });

    private Task<Reply> PlaceAsync(decimal expectedTotal, string? code, string? phone = null, Guid? variant = null) =>
        _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders", Body(expectedTotal, code, phone: phone, variant: variant));

    private object Body(decimal expectedTotal, string? code, string? phone = null, Guid? variant = null, string? source = null, Guid? id = null) => new
    {
        id = id ?? Guid.NewGuid(), trackingToken = NewToken(), lines = new[] { new { variantId = variant ?? _book, quantity = 1 } }, delivery = "Pickup", payment = "OnReceipt", expectedTotal, code, source,
        contact = new { name = "Lan", phone = phone ?? $"09{Random.Shared.Next(10_000_000, 99_999_999)}" },
    };
}
