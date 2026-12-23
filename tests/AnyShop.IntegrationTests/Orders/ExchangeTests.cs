using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.Exchanges.QuoteExchange;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Rule 7.4: a return plus a new sale, with one amount to collect or refund.</summary>
public sealed class ExchangeTests(Shop shop) : IClassFixture<Shop>
{
    [Theory]
    [InlineData(80_000, 120_000, 40_000)]
    [InlineData(80_000, 50_000, -30_000)]
    [InlineData(80_000, 80_000, 0)]
    public async Task Only_the_difference_moves_as_cash(decimal oldPrice, decimal newPrice, decimal difference)
    {
        var (old, other) = (await shop.AddBookAsync(price: oldPrice, stock: 1), await shop.AddBookAsync(price: newPrice, stock: 1));
        var order = await shop.SellOkAsync(old, total: oldPrice);
        var before = (await shop.GetShiftAsync()).Cash.Expected;

        var quote = (await shop.PostAsync("/api/exchanges/quote", Body(order, other))).Read<ExchangeQuoteResponse>();
        Assert.Equal((oldPrice, newPrice, difference), (quote.Returned, quote.Sale.Total, quote.Difference));
        var reply = await ExchangeAsync(order, other, difference);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);

        var (after, taken) = (await shop.GetOrderAsync(order.Id), reply.Read<OrderResponse>());
        Assert.Equal(("Refunded", "Paid"), (after.PaymentStatus, taken.PaymentStatus));
        Assert.Equal((order.Number, taken.Number), (taken.ExchangedFrom!.Number, after.Returns.Single().ExchangedFor!.Number));
        Assert.Equal((oldPrice, newPrice), (after.Refunds.Sum(r => r.Amount), taken.Payments.Sum(p => p.Amount)));
        Assert.Equal(before + difference, (await shop.GetShiftAsync()).Cash.Expected);
        Assert.Equal((1m, 0m), (await shop.OnHandAsync(old), await shop.OnHandAsync(other)));

        // The new goods can come back like any others. The money for them is cash, whatever paid for them.
        Assert.Equal(newPrice, (await shop.ReturnPartAsync(taken, 1)).Read<OrderResponse>().Refunds.Single().Amount);
    }

    [Fact]
    public async Task The_same_product_can_be_swapped_even_if_it_is_the_last_one()
    {
        var book = await shop.AddBookAsync(stock: 1);
        var order = await shop.SellOkAsync(book);
        Assert.Equal(HttpStatusCode.Created, (await ExchangeAsync(order, book, 0)).Status);
        Assert.Equal(0, await shop.OnHandAsync(book));
    }

    [Fact]
    public async Task An_exchange_that_cannot_finish_saves_neither_half()
    {
        var (book, missing) = (await shop.AddBookAsync(stock: 1), await shop.AddBookAsync(price: 90_000));
        var order = await shop.SellOkAsync(book);

        Assert.Equal("insufficient_stock", (await ExchangeAsync(order, missing, 10_000)).ErrorCode);
        Assert.Equal("total_changed", (await ExchangeAsync(order, missing, 0)).ErrorCode);

        var after = await shop.GetOrderAsync(order.Id);
        Assert.Equal((0, 0, "Paid"), (after.Returns.Count, after.Refunds.Count, after.PaymentStatus));
        Assert.Equal(0, await shop.OnHandAsync(book));
    }

    [Fact]
    public async Task An_exchange_sent_twice_or_twice_for_the_same_goods_happens_once()
    {
        var (book, other) = (await shop.AddBookAsync(stock: 1), await shop.AddBookAsync(stock: 5));
        var order = await shop.SellOkAsync(book);
        var id = Guid.NewGuid();
        var lockOrder = $"SELECT 1 FROM orders WHERE id = '{order.Id}' FOR UPDATE";

        var replies = await shop.Database.OverlapAsync(lockOrder,
            () => ExchangeAsync(order, other, 0, id), () => ExchangeAsync(order, other, 0, id), () => ExchangeAsync(order, other, 0));

        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Equal(2, replies.Count(r => r.Status == HttpStatusCode.OK || r.ErrorCode == "already_returned"));
        Assert.Equal(4, await shop.OnHandAsync(other));
        Assert.Single((await shop.GetOrderAsync(order.Id)).Returns);
    }

    [Fact]
    public async Task A_return_and_an_exchange_with_the_same_id_at_once_are_told_apart()
    {
        var (book, other) = (await shop.AddBookAsync(stock: 2), await shop.AddBookAsync(stock: 1));
        var (first, second) = (await shop.SellOkAsync(book), await shop.SellOkAsync(book));
        var id = Guid.NewGuid();
        var replies = await shop.Database.OverlapAsync($"SELECT 1 FROM orders WHERE id IN ('{first.Id}', '{second.Id}') FOR UPDATE",
            () => shop.ReturnAsync(id, first), () => ExchangeAsync(second, other, 0, id));

        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Single(replies, r => r.ErrorCode == "request_id_reused");
    }

    [Fact]
    public async Task Exchanges_in_both_directions_at_once_do_not_deadlock()
    {
        var (first, second) = (await shop.AddBookAsync(price: 50_000, stock: 40), await shop.AddBookAsync(price: 90_000, stock: 40));
        for (var round = 0; round < 10; round++)
        {
            var orders = new[]
            {
                await shop.SellOkAsync(first, total: 50_000), await shop.SellOkAsync(second, total: 90_000), await shop.SellOkAsync(second, total: 90_000),
            };
            var replies = await Task.WhenAll(
                ExchangeAsync(orders[0], second, 40_000), ExchangeAsync(orders[1], first, -40_000), ExchangeAsync(orders[2], first, -40_000),
                shop.SellAsync(Guid.NewGuid(), 140_000, (second, 1), (first, 1)));
            Assert.All(replies, r => Assert.True(r.Status == HttpStatusCode.Created, r.Body));
        }
    }

    private static object Body(OrderResponse order, Guid variantId) => new
    {
        orderId = order.Id, returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        lines = new[] { new { variantId, quantity = 1 } },
    };

    private Task<Reply> ExchangeAsync(OrderResponse order, Guid variantId, decimal expectedDifference, Guid? id = null) =>
        shop.PostAsync("/api/exchanges", new
        {
            id = id ?? Guid.NewGuid(), orderId = order.Id, expectedDifference,
            returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
            lines = new[] { new { variantId, quantity = 1 } },
        });
}
