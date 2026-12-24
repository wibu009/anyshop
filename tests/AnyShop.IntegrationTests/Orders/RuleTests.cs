using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Domain;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;
using AnyShop.Modules.Orders.Application.Offline.GetOfflineSales;
using AnyShop.Modules.Orders.Application.Offline.GetPriceList;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Application.Rules.GetRules;
using AnyShop.Modules.Orders.Application.Rules.TryRule;
using AnyShop.Modules.Orders.Domain.Rules;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>The milestone 15 acceptance check: a shop makes its own rules without code, and they hold for every sale.</summary>
public sealed class RuleTests : IAsyncLifetime
{
    private Shop _shop = null!;

    public async ValueTask InitializeAsync() => _shop = await Shop.StartAsync();

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    /// <summary>Made by an independent program. The same file is a test of a till without a connection.</summary>
    [Fact]
    public void The_rules_calculate_what_a_till_calculates()
    {
        var cases = JsonSerializer.Deserialize<List<RuleCase>>(File.ReadAllText(Path.Combine(Shop.RepositoryFolder, "tests", "rules.json")), ShopFactory.Json)!;
        Assert.True(cases.Count >= 300);
        Assert.All(cases, c =>
        {
            var currency = Currency.FromCode(c.Currency);
            var problems = new List<(string, string)>();
            var rules = c.Rules.ConvertAll(r => RuleFile.Read(r.Key, r.Value, currency, problems));
            Assert.Empty(problems);
            var outcome = RuleBook.Apply(rules!, c.Lines.ConvertAll(l => new RuleLine(l.Kind, l.Product, l.Quantity, l.UnitPrice)),
                new RuleMoment(Enum.Parse<RulePlace>(c.Moment.Place, ignoreCase: true), c.Moment.Day, TimeOnly.Parse(c.Moment.Time)), currency);
            Assert.Equal(c.Discounts, outcome.Discounts);
            Assert.Equal(c.Applied.Select(a => (a.Key, a.Amount)), outcome.Applied.Select(a => (a.Rule.Key, a.Amount)));
        });
    }

    [Fact]
    public async Task A_rule_makes_a_sale_cheaper_and_every_return_fair()
    {
        var (cheap, dear) = (await _shop.AddBookAsync(price: 30_000, stock: 10), await _shop.AddBookAsync(price: 90_000, stock: 10));
        await PublishAsync("three", new { name = "Three for two", then = new { @do = "cheapestFree", every = 3, kind = "book" } });

        var quote = await QuoteAsync((cheap, 1), (dear, 2));
        Assert.Equal((210_000m, 30_000m, 180_000m), (quote.Subtotal, quote.Discount, quote.Total));
        Assert.Equal(("three", "Three for two", "CheapestFree", 30_000m), Assert.Single(quote.Rules) is var r ? (r.Key, r.Name, r.Do, r.Amount) : default);
        Assert.Empty((await QuoteAsync((cheap, 1), (dear, 1))).Rules);

        // The customer saw the price without the rule: the server decides.
        Assert.Equal("total_changed", (await _shop.SellAsync(Guid.NewGuid(), 210_000, (cheap, 1), (dear, 2))).ErrorCode);
        var sold = await _shop.SellAsync(Guid.NewGuid(), 180_000, (cheap, 1), (dear, 2));
        Assert.True(sold.Status == HttpStatusCode.Created, sold.Body);
        var order = sold.Read<OrderResponse>();
        Assert.Equal((180_000m, 30_000m), (order.Total, Assert.Single(order.Rules).Amount));

        // Whoever brings the two paid books back does not keep a free one.
        var line = order.Lines.Single(l => l.VariantId == dear);
        var returned = await _shop.ReturnAsync(Guid.NewGuid(), order, line.Id);
        Assert.True(returned.Status == HttpStatusCode.Created, returned.Body);
        order = await _shop.GetOrderAsync(order.Id);
        Assert.Equal(154_286, order.Returns.Single().Amount);

        // The rule goes away, and the order stays as it was.
        await _shop.Owner.PublishAsync(new Change("rules", "three", null));
        Assert.Empty((await QuoteAsync((cheap, 1), (dear, 2))).Rules);
        Assert.Equal("Three for two", (await _shop.GetOrderAsync(order.Id)).Rules.Single().Name);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_cashier_gives_a_discount_on_top_and_has_the_same_limit_as_before()
    {
        var book = await _shop.AddBookAsync(price: 100_000, stock: 10);
        await PublishAsync("half", new { name = "Half price", then = new { @do = "percent", percent = 50 } });
        await _shop.Owner.PublishAsync(new Change("settings", "max-discount-percent", new { value = 10 }));
        Task<Reply> Quote(decimal percent) => _shop.PostAsync("/api/counter-sales/quote", new { locationId = _shop.LocationId, lines = new[] { new { variantId = book, quantity = 1 } }, discount = new { percent } });
        Assert.Equal(45_000, (await Quote(10)).Read<QuoteResponse>().Total);
        Assert.Contains("at most 10%", (await Quote(11)).Body);
    }

    [Fact]
    public async Task A_rule_can_refuse_a_sale_or_ask_first()
    {
        var book = await _shop.AddBookAsync(stock: 10);
        await PublishAsync("two", new { name = "Two each", @if = new[] { new { what = "pieces", kind = "book", atLeast = 3 } }, then = new { @do = "refuse", text = "At most 2 books for each customer." } });
        await PublishAsync("age", new { name = "Adults only", then = new { @do = "confirm", text = "The customer is 18 or older." } });
        await PublishAsync("bag", new { name = "Bag", then = new { @do = "remind", text = "Offer a bag." } });

        // A quote still shows the price, and says what is in the way.
        Assert.Equal(["Confirm", "Remind", "Refuse"], (await QuoteAsync((book, 3))).Rules.Select(r => r.Do));
        var refused = await SellAsync(240_000, 3, "age");
        Assert.Equal(("rule_refused", true), (refused.ErrorCode, refused.Body.Contains("At most 2 books")));
        Assert.Equal("rule_confirmation", (await SellAsync(160_000, 2)).ErrorCode);
        Assert.Equal(10, await _shop.OnHandAsync(book));
        var sold = await SellAsync(160_000, 2, "age");
        Assert.True(sold.Status == HttpStatusCode.Created, sold.Body);
        Assert.Equal([("Confirm", "The customer is 18 or older."), ("Remind", "Offer a bag.")], sold.Read<OrderResponse>().Rules.Select(r => (r.Do, r.Text)));

        Task<Reply> SellAsync(decimal expectedTotal, int quantity, params string[] confirmedRules) => _shop.PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal, lines = new[] { new { variantId = book, quantity } }, confirmedRules,
        });
    }

    [Fact]
    public async Task The_web_shop_has_the_same_rules()
    {
        await _shop.OpenWebShopAsync();
        await _shop.SetAsync("web-delivery-fee", 30_000);
        var book = await _shop.AddBookAsync(price: 100_000, stock: 20);
        await PublishAsync("free", new { name = "Free delivery", where = "web", @if = new[] { new { what = "amount", atLeast = 200_000 } }, then = new { @do = "freeDelivery" } });
        await PublishAsync("ten", new { name = "Ten off", where = "web", @if = new[] { new { what = "pieces", atLeast = 2 } }, then = new { @do = "percent", percent = 10 } });
        await PublishAsync("age", new { name = "Adults only", then = new { @do = "confirm", text = "I am 18 or older." } });
        await PublishAsync("many", new { name = "Not too many", @if = new[] { new { what = "pieces", atLeast = 6 } }, then = new { @do = "refuse", text = "At most 5." } });

        Assert.Equal((100_000m, 30_000m), (await CartAsync(1)) is var one ? (one.GoodsTotal, one.DeliveryFee) : default);
        var two = await CartAsync(2);
        Assert.Equal((180_000m, 0m, 180_000m), (two.GoodsTotal, two.DeliveryFee, two.Total));
        Assert.Equal(["age", "free", "ten"], two.Rules.Select(r => r.Key));
        Assert.Equal(["At most 5."], (await CartAsync(6)).Problems);
        Assert.Equal(200_000, (await QuoteAsync((book, 2))).Total);

        var order = WebShopClient.NewOrder(180_000, [(book, 2)]);
        Assert.Equal("rule_confirmation", (await _shop.PlaceAsync(order)).ErrorCode);
        var body = JsonSerializer.SerializeToNode(order.Body, ShopFactory.Json)!.AsObject();
        body["confirmedRules"] = new JsonArray("age");
        var placed = await _shop.PlaceAsync(order with { Body = body });
        Assert.True(placed.Status == HttpStatusCode.Created, placed.Body);
        Assert.Equal([0m, 0m, 20_000m], (await _shop.GetOrderAsync(order)).Rules.Select(r => r.Amount));

        async Task<CartResponse> CartAsync(int quantity) =>
            (await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/cart", new { lines = new[] { new { variantId = book, quantity } }, delivery = "Delivery" })).Read<CartResponse>();
    }

    /// <summary>Rule 8.1: the customer has paid, so the server believes the till and shows what does not fit.</summary>
    [Fact]
    public async Task A_till_without_a_connection_applies_the_rules_itself()
    {
        var (till, book) = (Guid.NewGuid(), await _shop.AddBookAsync(price: 100_000, stock: 20));
        var owner = (await _shop.GetAsync<JsonElement>("/api/auth/me")).GetProperty("id").GetGuid();
        await _shop.PostAsync("/api/offline-tills", new { id = till, locationId = _shop.LocationId, name = "Front desk" });
        await _shop.Owner.ConfirmAsync();
        await _shop.PostAsync($"/api/offline-tills/{till}/allow", new { });
        await PublishAsync("half", new { name = "Half", @if = new[] { new { what = "pieces", kind = "book", atLeast = 2 } }, then = new { @do = "percent", percent = 50 } });

        var list = (await _shop.GetAsync<TillState>($"/api/offline-tills/{till}/price-list")).PriceList!;
        Assert.Equal(("half", "book"), (Assert.Single(list.Rules).Key, list.Items.Single(i => i.Id == book).Kind));
        var right = await SyncAsync(1, 100_000, 100_000);
        Assert.Equal((100_000m, 100_000m, "Half"), (right.Total, right.Discount, Assert.Single(right.Rules).Name));
        await SyncAsync(2, 0, 200_000);
        var problems = (await _shop.GetAsync<List<OfflineSaleResponse>>("/api/offline-sales?open=true")).Single().Problems;
        Assert.Contains("took 0 off, but now they would take 100000 off", string.Join(" ", problems));
        await _shop.CheckBooksAsync();

        async Task<OrderResponse> SyncAsync(int number, decimal ruleDiscount, decimal total)
        {
            var (id, now) = (Guid.NewGuid(), _shop.Factory.Clock.GetUtcNow());
            var reply = await _shop.PostAsync("/api/offline-sales", new
            {
                id, tillId = till, number = $"T1-{number:D6}", soldAt = now, soldBy = owner, pricesFrom = now.AddMinutes(-5), pricesIncludeTax = true, total, cashShiftId = _shop.ShiftId,
                lines = new[] { new { variantId = book, quantity = 2, unitPrice = 100_000, taxRate = 0, ruleDiscount } },
                rules = ruleDiscount == 0 ? [] : new[] { new { key = "half", name = "Half", @do = "Percent", amount = ruleDiscount } },
            });
            Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
            return await _shop.GetOrderAsync(id);
        }
    }

    /// <summary>It works on the clock and in the calendar of the shop, not of the server.</summary>
    [Fact]
    public async Task A_rule_counts_at_its_hours()
    {
        var book = await _shop.AddBookAsync(price: 100_000, stock: 10);
        var local = TimeZoneInfo.ConvertTime(_shop.Factory.Clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"));
        var (after, before) = (local.AddHours(1), local.AddHours(3));
        await PublishAsync("happy", new { name = "Happy hour", after = $"{after:HH:mm}", before = $"{before:HH:mm}", then = new { @do = "percent", percent = 20 } });
        Assert.Equal(100_000, (await QuoteAsync((book, 1))).Total);
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(2));
        Assert.Equal(80_000, (await QuoteAsync((book, 1))).Total);
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(2));
        Assert.Equal(100_000, (await QuoteAsync((book, 1))).Total);
    }

    [Fact]
    public async Task A_person_reads_the_rule_in_words_and_tries_it_first()
    {
        var book = await _shop.AddBookAsync(price: 100_000, stock: 10);
        await _shop.SellOkAsync(book, 1, 100_000);
        await _shop.SellOkAsync(book, 3, 300_000);
        var rule = new { name = "Big sale", where = "counter", @if = new[] { new { what = "amount", atLeast = 200_000 } }, then = new { @do = "percent", percent = 60, kind = "book" }, alone = true };
        var trial = (await _shop.PostAsync("/api/rules/try", rule)).Read<RuleTrial>();
        Assert.Equal("At the counter: if the goods cost at least 200,000 VND, 60% off “Book”, not together with other rules.", trial.Sentence);
        Assert.Equal((2, 1, 180_000m, 180_000m), (trial.Orders, trial.Hits, trial.Discount, Assert.Single(trial.Examples).Discount));
        Assert.Equal(2, await _shop.CountAsync("orders", "total > 0"));

        var draft = await _shop.PostAsync("/api/configuration/drafts", new { title = "Rule", changes = new[] { new { section = "rules", key = "big", value = rule } } });
        Assert.Contains("60% is a lot", string.Join(" ", draft.Read<DraftResponse>().Preview.Single().Warnings));
        Assert.Empty(await _shop.GetAsync<List<ShopRuleResponse>>("/api/rules"));
        await PublishAsync("big", rule);
        Assert.Equal(trial.Sentence, Assert.Single(await _shop.GetAsync<List<ShopRuleResponse>>("/api/rules")).Sentence);
    }

    [Theory]
    [InlineData("""{"name":"x","then":{"do":"percent","percent":10},"iff":[]}""", "This is not a rule")]
    [InlineData("""{"name":"x","then":{"do":"percent","percent":10},"if":[{"what":"weather","atLeast":1}]}""", "This is not a rule")]
    [InlineData("""{"name":"x","then":{"do":"percent"}}""", "more than 0 and at most 100")]
    [InlineData("""{"name":"x","then":{"do":"percent","percent":10,"amount":5}}""", "Only \"amount\" has one")]
    [InlineData("""{"name":"x","then":{"do":"amount","amount":10.5}}""", "as the currency writes it")]
    [InlineData("""{"name":"x","then":{"do":"cheapestFree","every":1}}""", "2 to 1000")]
    [InlineData("""{"name":"x","then":{"do":"refuse"}}""", "Write what people read")]
    [InlineData("""{"name":"x","where":"counter","then":{"do":"freeDelivery"}}""", "delivers nothing")]
    [InlineData("""{"name":"x","after":"25:00","then":{"do":"percent","percent":10}}""", "looks like 18:30")]
    [InlineData("""{"name":"x","from":"2026-12-24","to":"2026-12-01","then":{"do":"percent","percent":10}}""", "before the first one")]
    [InlineData("""{"name":"x","if":[{"what":"pieces"}],"then":{"do":"percent","percent":10}}""", "at least or at most")]
    [InlineData("""{"then":{"do":"percent","percent":10}}""", "Give the rule a name")]
    [InlineData("""{"name":"x"}""", "Say what happens")]
    [InlineData("""{"name":"x","then":{"do":"percent","percent":10,"product":"00000000-0000-0000-0000-000000000009"}}""", "a product that does not exist", true)]
    public async Task A_rule_that_makes_no_sense_never_counts(string rule, string message, bool isOnlyInDraft = false)
    {
        var value = JsonNode.Parse(rule)!;
        if (!isOnlyInDraft)
        {
            Assert.Contains(message, string.Join(" ", (await _shop.PostAsync("/api/rules/try", value)).Read<RuleTrial>().Problems.Values));
        }

        var draft = await _shop.PostAsync("/api/configuration/drafts", new { title = "Rule", changes = new[] { new { section = "rules", key = "x", value } } });
        Assert.Contains(message, string.Join(" ", draft.Read<DraftResponse>().Problems.Select(p => p.Message)));
    }

    private async Task PublishAsync(string key, object rule) => await _shop.Owner.PublishAsync(new Change("rules", key, rule));

    private async Task<QuoteResponse> QuoteAsync(params (Guid VariantId, decimal Quantity)[] lines)
    {
        var reply = await _shop.PostAsync("/api/counter-sales/quote", new { locationId = _shop.LocationId, lines = lines.Select(l => new { l.VariantId, l.Quantity }) });
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        return reply.Read<QuoteResponse>();
    }

    private sealed record RuleCase(string Currency, List<KeyedRule> Rules, List<CaseLine> Lines, CaseMoment Moment, List<decimal> Discounts, List<CaseApplied> Applied);

    private sealed record KeyedRule(string Key, JsonObject Value);

    private sealed record CaseLine(string Kind, Guid Product, decimal Quantity, decimal UnitPrice);

    private sealed record CaseMoment(string Place, DateOnly Day, string Time);

    private sealed record CaseApplied(string Key, decimal Amount);
}
