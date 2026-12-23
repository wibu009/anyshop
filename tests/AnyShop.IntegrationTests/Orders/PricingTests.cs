using System.Net;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Returns;

namespace AnyShop.IntegrationTests.Orders;

public sealed class PricingTests(Shop shop) : IClassFixture<Shop>
{
    private static readonly PricingRules Rules = new(PricesIncludeTax: true, MaxDiscountPercent: 100);

    /// <summary>
    /// Checks the promises of rules 1.3 to 1.6 and 7.1 on thousands of random sales: nothing is negative, the
    /// lines add up to the total, and returning everything in random steps pays back exactly what was paid.
    /// </summary>
    [Theory]
    [InlineData("VND")]
    [InlineData("USD")]
    [InlineData("KWD")]
    public void Every_sale_adds_up_and_can_be_returned_to_the_last_unit(string code)
    {
        var (random, currency) = (new Random(20261223), Currency.FromCode(code));
        var smallest = (decimal)Math.Pow(10, -currency.Decimals);
        for (var round = 0; round < 3_000; round++)
        {
            var items = Enumerable.Range(0, random.Next(1, 6)).Select(_ =>
            {
                var (quantity, price) = (random.Next(1, 8), random.Next(0, 5) == 0 ? random.Next(0, 4) * smallest : random.Next(1, 200_000) * smallest);
                return Item(price, quantity, taxRate: new[] { 0m, 5m, 8m, 10m, 8.25m }[random.Next(5)], random.Next(3) switch
                {
                    0 => new Discount(random.Next(0, 10_001) / 100m, null),
                    1 => new Discount(null, currency.Round(price * quantity * random.Next(0, 101) / 100)),
                    _ => null,
                });
            }).ToList();
            var includesTax = random.Next(2) == 0;
            var priced = SalePricing.Price(items, new Discount(random.Next(0, 10_001) / 100m, null), Rules with { PricesIncludeTax = includesTax }, currency);
            Assert.True(priced.IsSuccess, priced.Error?.Message);
            var order = Sell(priced.Value, currency);

            Assert.Equal(order.Total, order.Lines.Sum(l => l.LineTotal));
            foreach (var line in order.Lines)
            {
                var full = currency.Round(line.UnitPrice * line.Quantity);
                Assert.True(line is { LineTotal: >= 0, TaxAmount: >= 0, Discount: >= 0, OrderDiscount: >= 0 });
                Assert.Equal(full, line.LineTotal - (includesTax ? 0 : line.TaxAmount) + line.Discount + line.OrderDiscount);
                Assert.Equal(line.LineTotal, currency.Round(line.LineTotal));
            }

            var (returned, amounts) = (new Dictionary<Guid, decimal>(), new List<ReturnLine>());
            foreach (var line in order.Lines.SelectMany(l => Enumerable.Repeat(l, (int)l.Quantity)).OrderBy(_ => random.Next()))
            {
                var part = order.TakeBack(Guid.NewGuid(), [new ReturnedItem(line.Id, 1, ReturnCondition.Resellable)], returned, false, currency,
                    Actor.System, "", DateTimeOffset.UnixEpoch).Value.Lines.Single();
                Assert.True(part is { Amount: >= 0, TaxAmount: >= 0 });
                returned[line.Id] = returned.GetValueOrDefault(line.Id) + 1;
                amounts.Add(part);
            }

            Assert.Equal((order.Total, order.Lines.Sum(l => l.TaxAmount)), (amounts.Sum(a => a.Amount), amounts.Sum(a => a.TaxAmount)));
        }
    }

    [Theory]
    [InlineData(true, 110_000, 10_000)]
    [InlineData(false, 121_000, 11_000)]
    public void Tax_is_inside_or_on_top_of_the_price(bool includesTax, decimal total, decimal tax)
    {
        var line = SalePricing.Price([Item(110_000, 1, taxRate: 10)], null, Rules with { PricesIncludeTax = includesTax }, Currency.FromCode("VND")).Value.Single();
        Assert.Equal((total, tax), (line.LineTotal, line.TaxAmount));
    }

    /// <summary>10% of 19.95 and of 29.95 is 2.00 and 3.00 after rounding, but 10% of both together is 4.99.</summary>
    [Fact]
    public void Exactly_the_allowed_discount_on_every_line_is_allowed()
    {
        Result<IReadOnlyList<OrderLine>> Price(decimal percent) => SalePricing.Price(
            [Item(19.95m, 1, 0, new Discount(percent, null)), Item(29.95m, 1, 0, new Discount(percent, null))], null,
            Rules with { MaxDiscountPercent = 10 }, Currency.FromCode("USD"));
        Assert.Equal(44.90m, Price(10).Value.Sum(l => l.LineTotal));
        Assert.False(Price(10.2m).IsSuccess);
    }

    [Fact]
    public async Task Edge_case_7_three_discounted_items_returned_one_at_a_time_pay_back_exactly_what_was_paid()
    {
        var book = await shop.AddBookAsync(price: 33_333, stock: 3);
        // 99,999 with 10% off is 89,999.1, so three equal parts cannot exist.
        var reply = await SellAsync(shop, 89_999, new { lines = new[] { new { variantId = book, quantity = 3 } }, discount = new { percent = 10 } });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        var order = reply.Read<OrderResponse>();
        Assert.Equal((99_999m, 10_000m, 89_999m), (order.Subtotal, order.Discount, order.Total));

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await shop.ReturnPartAsync(order, 1)).Status);
        }

        var after = await shop.GetOrderAsync(order.Id);
        Assert.Equal([30_000, 29_999, 30_000], after.Returns.Select(r => r.Amount));
        Assert.Equal((89_999m, "Refunded"), (after.Refunds.Sum(r => r.Amount), after.PaymentStatus));
        Assert.Equal("already_returned", (await shop.ReturnPartAsync(order, 1)).ErrorCode);
        Assert.Equal(3, await shop.OnHandAsync(book));
    }

    [Fact]
    public async Task A_line_discount_and_an_order_discount_are_copied_to_the_lines()
    {
        var (cheap, dear) = (await shop.AddBookAsync(price: 40_000, stock: 5), await shop.AddBookAsync(price: 100_000, stock: 5));
        var sale = new
        {
            lines = new object[] { new { variantId = cheap, quantity = 1 }, new { variantId = dear, quantity = 1, discount = new { amount = 20_000 } } },
            discount = new { amount = 12_000 }, discountReason = " Regular customer ",
        };

        var quote = (await shop.PostAsync("/api/counter-sales/quote", new { locationId = shop.LocationId, sale.lines, sale.discount })).Read<QuoteResponse>();
        Assert.Equal((140_000m, 32_000m, 108_000m), (quote.Subtotal, quote.Discount, quote.Total));
        var order = (await SellAsync(shop, quote.Total, sale)).Read<OrderResponse>();

        Assert.Equal([(0m, 4_000m, 36_000m), (20_000m, 8_000m, 72_000m)], order.Lines.Select(l => (l.Discount, l.OrderDiscount, l.LineTotal)));
        Assert.Equal("Regular customer", order.DiscountReason);
    }

    [Theory]
    [InlineData("""{"percent":100.01}""")]
    [InlineData("""{"percent":-1}""")]
    [InlineData("""{"percent":10.001}""")]
    [InlineData("""{"amount":-5}""")]
    [InlineData("""{"amount":0.5}""")]
    [InlineData("""{"amount":80001}""")]
    [InlineData("""{"percent":10,"amount":5}""")]
    [InlineData("{}")]
    public async Task Impossible_discounts_are_refused(string discount)
    {
        var book = await shop.AddBookAsync(stock: 1);
        var value = System.Text.Json.JsonDocument.Parse(discount).RootElement;
        var onOrder = await SellAsync(shop, 0, new { lines = new[] { new { variantId = book, quantity = 1 } }, discount = value });
        var onLine = await SellAsync(shop, 0, new { lines = new[] { new { variantId = book, quantity = 1, discount = value } } });
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (onOrder.Status, onLine.Status));
    }

    [Fact]
    public async Task A_gift_costs_nothing_and_can_come_back()
    {
        var book = await shop.AddBookAsync(stock: 1);
        var before = (await shop.GetShiftAsync()).Cash.Expected;
        var gift = (await SellAsync(shop, 0, new { lines = new[] { new { variantId = book, quantity = 1 } }, discount = new { percent = 100 } })).Read<OrderResponse>();
        Assert.Equal(("Paid", 0m), (gift.PaymentStatus, gift.Total));

        var back = await shop.ReturnPartAsync(gift, 1);
        Assert.True(back.Status == HttpStatusCode.Created, back.Body);
        Assert.Equal((1m, before), (await shop.OnHandAsync(book), (await shop.GetShiftAsync()).Cash.Expected));
    }

    [Fact]
    public async Task A_shop_decides_about_discounts_tax_and_returns_without_code()
    {
        await using var own = await Shop.StartAsync();
        var book = await own.AddBookAsync(price: 100_000, stock: 10);
        var before = await own.SellOkAsync(book, total: 100_000);
        await own.Owner.PublishAsync(
            new Change("settings", "max-discount-percent", new { value = 20 }), new Change("settings", "discount-reason-required", new { value = true }),
            new Change("settings", "prices-include-tax", new { value = false }), new Change("settings", "return-days", new { value = 7 }),
            new Change("productTypes", "book", new
            {
                name = "Book", taxRate = 10, attributes = new[] { new { key = "a1", name = "Author", kind = "Text", required = true } },
            }));
        object Sale(int percent, string? reason) =>
            new { lines = new[] { new { variantId = book, quantity = 1 } }, discount = new { percent }, discountReason = reason };

        Assert.Contains("at most 20%", (await SellAsync(own, 0, Sale(21, "Friend"))).Body);
        Assert.Contains("why", (await SellAsync(own, 88_000, Sale(20, " "))).Body);
        var order = (await SellAsync(own, 88_000, Sale(20, "Friend"))).Read<OrderResponse>();

        Assert.Equal((88_000m, 8_000m, false), (order.Total, order.Tax, order.PricesIncludeTax));
        Assert.Equal(88_000 - 8_000 - 50_000, order.Lines[0].Profit);
        Assert.Equal(7, (order.ReturnableUntil!.Value - order.CreatedAt).TotalDays, 3);
        // Rule 9.2: the earlier order keeps what was true when it was sold.
        Assert.Equal((100_000m, 0m, null), (before.Total, (await own.GetOrderAsync(before.Id)).Tax, (await own.GetOrderAsync(before.Id)).ReturnableUntil));

        await own.Database.ExecuteAsync($"UPDATE orders SET returnable_until = now() - interval '1 minute' WHERE id = '{order.Id}'");
        Assert.Equal("return_too_late", (await own.ReturnPartAsync(order, 1)).ErrorCode);
        var exception = await own.PostAsync("/api/returns", new
        {
            id = Guid.NewGuid(), orderId = order.Id, allowLate = true, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        });
        Assert.Equal(88_000, exception.Read<OrderResponse>().Refunds.Single().Amount);
        Assert.Contains($"Took goods of order {order.Number} back after", await own.Owner.GetStringAsync("/api/audit-log", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_sale_beyond_any_real_amount_is_refused_and_not_an_error()
    {
        var book = await shop.AddBookAsync(price: 100_000_000_000, stock: 1);
        var reply = await SellAsync(shop, 0, new { lines = new[] { new { variantId = book, quantity = 1_000_000 } }, discount = new { percent = 3 } });
        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
    }

    internal static Task<Reply> SellAsync(Shop shop, decimal expectedTotal, object sale)
    {
        var body = System.Text.Json.JsonSerializer.SerializeToNode(sale, ShopFactory.Json)!.AsObject();
        body["id"] ??= Guid.NewGuid();
        body["locationId"] = shop.LocationId;
        body["expectedTotal"] = expectedTotal.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return shop.PostAsync("/api/counter-sales", body);
    }

    private static PricedItem Item(decimal price, decimal quantity, decimal taxRate, Discount? discount = null) =>
        new(Guid.NewGuid(), "Thing", "", "T", null, null, quantity, price, 0, taxRate, discount);

    private static Order Sell(IReadOnlyList<OrderLine> lines, Currency currency) =>
        Order.SellAtCounter(Guid.NewGuid(), "C-1", Guid.NewGuid(), currency, lines, new SaleTerms(true, null), null, null, Actor.System, "", DateTimeOffset.UnixEpoch);
}
