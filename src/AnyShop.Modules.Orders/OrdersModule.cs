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
    string Currency, decimal Total, DateTimeOffset CreatedAt);
public sealed record OrderLineResponse(
    Guid Id, Guid VariantId, string ProductName, string Sku, decimal Quantity, decimal UnitPrice, decimal LineTotal);
public sealed record OrderResponse(
    Guid Id, string Number, string Channel, Guid LocationId, string Status, string PaymentStatus, string FulfillmentStatus,
    string Currency, decimal Total, DateTimeOffset CreatedAt,
    IReadOnlyList<OrderLineResponse> Lines, IReadOnlyList<PaymentInfo> Payments);

public static class OrdersModule
{
    public static IServiceCollection AddOrders(this IServiceCollection services) =>
        services.AddScoped<CounterSales>();

    public static void MapOrders(this IEndpointRouteBuilder api)
    {
        api.MapPost("/counter-sales/quote", async (QuoteRequest request, CounterSales sales, CancellationToken ct) =>
            await sales.QuoteAsync(request, ct));
        api.MapPost("/counter-sales", async (
            SellRequest request, CounterSales sales, AnyShopDbContext db, IPayments payments, CancellationToken ct) =>
        {
            var created = await sales.SellAsync(request, ct);
            var order = await GetOrderAsync(request.Id, db, payments, ct);
            return created ? Results.Created($"/api/orders/{request.Id}", order) : Results.Ok(order);
        });
        api.MapGet("/orders", async (AnyShopDbContext db, CancellationToken ct) =>
            await db.Set<Order>().OrderByDescending(o => o.CreatedAt).Take(100)
                .Select(o => new OrderSummaryResponse(o.Id, o.Number, o.Status.ToString(), o.PaymentStatus.ToString(),
                    o.FulfillmentStatus.ToString(), o.Currency, o.Total, o.CreatedAt))
                .ToListAsync(ct));
        api.MapGet("/orders/{id:guid}", GetOrderAsync);
    }

    private static async Task<OrderResponse> GetOrderAsync(
        Guid id, AnyShopDbContext db, IPayments payments, CancellationToken ct)
    {
        var order = await db.Set<Order>().AsNoTracking().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct)
            ?? throw RuleException.NotFound("This order does not exist.");
        return new OrderResponse(order.Id, order.Number, order.Channel.ToString(), order.LocationId,
            order.Status.ToString(), order.PaymentStatus.ToString(), order.FulfillmentStatus.ToString(),
            order.Currency, order.Total, order.CreatedAt,
            [.. order.Lines.OrderBy(l => l.Position).Select(l => new OrderLineResponse(
                l.Id, l.VariantId, l.ProductName, l.Sku, l.Quantity, l.UnitPrice, l.LineTotal))],
            await payments.GetPaymentsAsync(id, ct));
    }
}
