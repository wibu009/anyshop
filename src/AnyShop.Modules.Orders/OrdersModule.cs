using AnyShop.Modules.Identity;
using AnyShop.Modules.Payments;
using AnyShop.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Orders;

public sealed record OrderSummaryResponse(
    Guid Id, string Number, string Status, string PaymentStatus, string FulfillmentStatus,
    string Currency, decimal Total, DateTimeOffset CreatedAt, ActorResponse Actor);

/// <param name="Profit">The profit at the time of sale. A later price, cost or return does not change it.</param>
public sealed record OrderLineResponse(
    Guid Id, Guid VariantId, string ProductName, string Sku, decimal Quantity, decimal UnitPrice, decimal LineTotal,
    decimal UnitCost, decimal Profit, decimal ReturnedQuantity);
public sealed record PaymentResponse(Guid Id, string Method, decimal Amount, DateTimeOffset CreatedAt, ActorResponse Actor);
public sealed record RefundResponse(
    Guid Id, Guid? ReturnId, string Method, decimal Amount, DateTimeOffset CreatedAt, ActorResponse Actor);
public sealed record ReturnLineResponse(Guid OrderLineId, decimal Quantity, string Condition);
public sealed record ReturnResponse(
    Guid Id, Guid LocationId, DateTimeOffset CreatedAt, ActorResponse Actor, IReadOnlyList<ReturnLineResponse> Lines);
public sealed record OrderResponse(
    Guid Id, string Number, string Channel, Guid LocationId, string Status, string PaymentStatus, string FulfillmentStatus,
    string Currency, decimal Total, DateTimeOffset CreatedAt, ActorResponse Actor,
    IReadOnlyList<OrderLineResponse> Lines, IReadOnlyList<PaymentResponse> Payments,
    IReadOnlyList<RefundResponse> Refunds, IReadOnlyList<ReturnResponse> Returns);

public static class OrdersModule
{
    public static IServiceCollection AddOrders(this IServiceCollection services) =>
        services.AddScoped<CounterSales>().AddScoped<CounterReturns>().AddScoped<OrderReader>();

    public static void MapOrders(this IEndpointRouteBuilder api)
    {
        api.MapPost("/counter-sales/quote", async (QuoteRequest request, CounterSales sales, CancellationToken ct) =>
            await sales.QuoteAsync(request, ct));
        api.MapPost("/counter-sales", async (
            SellRequest request, CounterSales sales, OrderReader orders, CancellationToken ct) =>
        {
            var created = await sales.SellAsync(request, ct);
            return Saved(created, await orders.GetAsync(request.Id, ct));
        });
        api.MapPost("/returns", async (
            ReturnRequest request, CounterReturns returns, OrderReader orders, CancellationToken ct) =>
        {
            var created = await returns.ReturnAsync(request, ct);
            return Saved(created, await orders.GetAsync(request.OrderId, ct));
        });
        api.MapGet("/orders", async (OrderReader orders, Guid? before, CancellationToken ct) =>
            await orders.ListAsync(before, ct));
        api.MapGet("/orders/{id:guid}", async (Guid id, OrderReader orders, CancellationToken ct) => await orders.GetAsync(id, ct));
    }

    /// <summary>The currency cannot change after the first order (rule 1.1).</summary>
    public static async Task CheckCurrencyAsync(AnyShopDbContext db, Currency currency, CancellationToken ct)
    {
        var used = await db.Set<Order>().Where(o => o.Currency != currency.Code).Select(o => o.Currency).FirstOrDefaultAsync(ct);
        if (used is not null)
        {
            throw new InvalidOperationException(
                $"Shop:Currency is {currency.Code}, but this shop already has orders in {used}. The currency cannot change after the first order.");
        }
    }

    private static IResult Saved(bool created, OrderResponse order) =>
        created ? Results.Created($"/api/orders/{order.Id}", order) : Results.Ok(order);
}

internal sealed class OrderReader(AnyShopDbContext db, IPayments payments, IActorNames actorNames, Currency currency)
{
    private const int PageSize = 100;

    /// <param name="before">The last order of the previous page; the next page continues after it.</param>
    public async Task<IEnumerable<OrderSummaryResponse>> ListAsync(Guid? before, CancellationToken ct)
    {
        var query = db.Set<Order>().AsNoTracking();
        if (before is { } lastId)
        {
            var lastTime = await db.Set<Order>().Where(o => o.Id == lastId).Select(o => (DateTimeOffset?)o.CreatedAt).SingleOrDefaultAsync(ct)
                ?? throw RuleException.NotFound("This order does not exist.");
            query = query.Where(o => o.CreatedAt < lastTime || (o.CreatedAt == lastTime && o.Id.CompareTo(lastId) < 0));
        }

        var orders = await query.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Take(PageSize).ToListAsync(ct);
        var name = await actorNames.LoadAsync(orders.Select(o => o.Actor), ct);
        return orders.Select(o => new OrderSummaryResponse(o.Id, o.Number, o.Status.ToString(), o.PaymentStatus.ToString(),
            o.FulfillmentStatus.ToString(), o.Currency, o.Total, o.CreatedAt, name(o.Actor)));
    }

    public async Task<OrderResponse> GetAsync(Guid id, CancellationToken ct)
    {
        var order = await db.Set<Order>().AsNoTracking().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct)
            ?? throw RuleException.NotFound("This order does not exist.");
        var returns = await db.Set<Return>().AsNoTracking().Include(r => r.Lines)
            .Where(r => r.OrderId == id).OrderBy(r => r.CreatedAt).ToListAsync(ct);
        var money = await payments.GetMoneyAsync(id, ct);
        var name = await actorNames.LoadAsync(
            [order.Actor, .. returns.Select(r => r.Actor), .. money.Payments.Select(p => p.Actor), .. money.Refunds.Select(r => r.Actor)], ct);
        var returned = returns.SelectMany(r => r.Lines).ToLookup(l => l.OrderLineId, l => l.Quantity);

        return new OrderResponse(order.Id, order.Number, order.Channel.ToString(), order.LocationId,
            order.Status.ToString(), order.PaymentStatus.ToString(), order.FulfillmentStatus.ToString(),
            order.Currency, order.Total, order.CreatedAt, name(order.Actor),
            [.. order.Lines.OrderBy(l => l.Position).Select(l => new OrderLineResponse(
                l.Id, l.VariantId, l.ProductName, l.Sku, l.Quantity, l.UnitPrice, l.LineTotal,
                l.UnitCost, l.LineTotal - currency.Round(l.UnitCost * l.Quantity), returned[l.Id].Sum()))],
            [.. money.Payments.Select(p => new PaymentResponse(p.Id, p.Method, p.Amount, p.CreatedAt, name(p.Actor)))],
            [.. money.Refunds.Select(r => new RefundResponse(r.Id, r.ReturnId, r.Method, r.Amount, r.CreatedAt, name(r.Actor)))],
            [.. returns.Select(r => new ReturnResponse(r.Id, r.LocationId, r.CreatedAt, name(r.Actor),
                [.. r.Lines.Select(l => new ReturnLineResponse(l.OrderLineId, l.Quantity, l.Condition.ToString()))]))]);
    }
}
