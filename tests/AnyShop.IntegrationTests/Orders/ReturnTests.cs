using System.Net;
using System.Security.Claims;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Domain;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

using AnyShop.Common.Application.Data;
namespace AnyShop.IntegrationTests.Orders;

public sealed class ReturnTests(Shop shop) : IClassFixture<Shop>
{
    [Fact]
    public async Task Return_restocks_refunds_and_keeps_the_order_completed()
    {
        var book = await shop.AddBookAsync(stock: 10);
        var order = await shop.SellOkAsync(book);

        var reply = await shop.ReturnAsync(Guid.NewGuid(), order);

        Assert.Equal(HttpStatusCode.Created, reply.Status);
        var after = reply.Read<OrderResponse>();
        Assert.Equal(("Completed", "Refunded", "Fulfilled"), (after.Status, after.PaymentStatus, after.FulfillmentStatus));
        Assert.Equal(80_000, Assert.Single(after.Refunds).Amount);
        Assert.Equal(1, after.Lines.Single().ReturnedQuantity);
        Assert.Equal("Resellable", Assert.Single(after.Returns).Lines.Single().Condition);
        Assert.Equal(10, await shop.OnHandAsync(book));

        var again = await shop.ReturnAsync(Guid.NewGuid(), order);
        Assert.Equal((HttpStatusCode.Conflict, "already_returned"), (again.Status, again.ErrorCode));
        Assert.Equal(10, await shop.OnHandAsync(book));
    }

    [Fact]
    public async Task Returning_one_of_two_lines_refunds_only_that_line()
    {
        var cheap = await shop.AddBookAsync(price: 30_000, stock: 5);
        var dear = await shop.AddBookAsync(price: 70_000, stock: 5);
        var order = (await shop.SellAsync(Guid.NewGuid(), 160_000, (cheap, 3), (dear, 1))).Read<OrderResponse>();

        var after = (await shop.ReturnAsync(Guid.NewGuid(), order, order.Lines[0].Id)).Read<OrderResponse>();

        Assert.Equal("PartiallyRefunded", after.PaymentStatus);
        Assert.Equal(90_000, after.Refunds.Single().Amount);
        Assert.Equal((5m, 4m), (await shop.OnHandAsync(cheap), await shop.OnHandAsync(dear)));

        after = (await shop.ReturnAsync(Guid.NewGuid(), order, order.Lines[1].Id)).Read<OrderResponse>();
        Assert.Equal("Refunded", after.PaymentStatus);
        Assert.Equal(160_000, after.Refunds.Sum(r => r.Amount));
    }

    /// <summary>The second product keeps enough refundable money on the order, so only rule 7.1 can stop the second return.</summary>
    [Fact]
    public async Task Edge_case_6_two_returns_of_the_same_goods_at_once_refund_once()
    {
        var book = await shop.AddBookAsync(stock: 10);
        var other = await shop.AddBookAsync(stock: 10);
        var order = (await shop.SellAsync(Guid.NewGuid(), 160_000, (book, 1), (other, 1))).Read<OrderResponse>();

        var replies = await shop.Database.OverlapAsync($"SELECT 1 FROM orders WHERE id = '{order.Id}' FOR UPDATE",
            () => shop.ReturnAsync(Guid.NewGuid(), order, order.Lines[0].Id),
            () => shop.ReturnAsync(Guid.NewGuid(), order, order.Lines[0].Id));

        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Single(replies, r => r.ErrorCode == "already_returned");
        Assert.Equal(80_000, (await shop.GetOrderAsync(order.Id)).Refunds.Sum(r => r.Amount));
        Assert.Equal(10, await shop.OnHandAsync(book));
    }

    /// <summary>
    /// Tests the money limit on its own, because whole-line returns can only reach it through the
    /// "already returned" check. Each refund alone is allowed; together they exceed the 80,000 paid.
    /// </summary>
    [Fact]
    public async Task Edge_case_6_two_refunds_that_together_exceed_the_payment_only_one_succeeds()
    {
        var order = await shop.SellOkAsync(await shop.AddBookAsync(stock: 1));

        var results = await shop.Database.OverlapAsync($"SELECT 1 FROM payments WHERE order_id = '{order.Id}' FOR UPDATE",
            () => RefundAsync(order.Id, 50_000),
            () => RefundAsync(order.Id, 50_000));

        Assert.Equal(["refund_too_large", "saved"], results.Order());
        Assert.Equal(50_000, (await shop.GetOrderAsync(order.Id)).Refunds.Sum(r => r.Amount));
        Assert.Equal("saved", await RefundAsync(order.Id, 30_000));
        Assert.Equal("refund_too_large", await RefundAsync(order.Id, 1));
    }

    [Fact]
    public async Task A_return_sent_twice_is_saved_once_and_its_id_cannot_be_reused()
    {
        var book = await shop.AddBookAsync(stock: 10);
        var order = await shop.SellOkAsync(book);
        var other = await shop.SellOkAsync(book);
        var id = Guid.NewGuid();

        var replies = await shop.Database.OverlapAsync($"SELECT 1 FROM orders WHERE id = '{order.Id}' FOR UPDATE",
            () => shop.ReturnAsync(id, order),
            () => shop.ReturnAsync(id, order));
        var different = await shop.ReturnAsync(id, other);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Created], replies.Select(r => r.Status).Order());
        Assert.Equal("request_id_reused", different.ErrorCode);
        Assert.Equal(1, await shop.CountAsync("refunds", $"order_id = '{order.Id}'"));
        Assert.Equal(0, await shop.CountAsync("refunds", $"order_id = '{other.Id}'"));
        Assert.Equal(9, await shop.OnHandAsync(book));
    }

    [Fact]
    public async Task Lines_of_another_order_cannot_be_returned()
    {
        var book = await shop.AddBookAsync(stock: 10);
        var order = await shop.SellOkAsync(book);
        var other = await shop.SellOkAsync(book);

        var reply = await shop.ReturnAsync(Guid.NewGuid(), order, other.Lines[0].Id);

        Assert.Equal(HttpStatusCode.NotFound, reply.Status);
        Assert.Equal(8, await shop.OnHandAsync(book));
    }

    private async Task<string> RefundAsync(Guid orderId, decimal amount)
    {
        await using var scope = shop.Factory.Services.CreateAsyncScope();
        var actor = new Actor(ActorType.Human, Guid.NewGuid(), OnBehalfOfId: null);
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, actor.Id.ToString()), new Claim("actor_type", nameof(ActorType.Human))])),
        };
        context.Features.Set(Access.ForOwner(actor, hasPasskey: false, confirmation: null, sessionVersion: 0));
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
        var payments = scope.ServiceProvider.GetRequiredService<IPayments>();
        var result = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().InTransactionAsync<string>(
            $"test:{Guid.NewGuid()}",
            async () =>
            {
                var refund = await payments.RefundAsync(
                    new ReturnRefund(orderId, ReturnId: null, shop.LocationId, shop.ShiftId, amount), CancellationToken.None);
                return refund.IsSuccess ? "saved" : refund.Error;
            }, CancellationToken.None);
        return result.IsSuccess ? result.Value : result.Error.Code;
    }
}
