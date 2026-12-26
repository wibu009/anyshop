using System.Net;
using System.Net.Sockets;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Online.CancelByCustomer;
using AnyShop.Modules.Orders.Application.Online.FindTracking;
using AnyShop.Modules.Orders.Application.Online.PayOnline;
using AnyShop.Modules.Orders.Application.Online.GetGoesWith;
using AnyShop.Modules.Orders.Application.Online.PlaceOrder;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Online.TrackOrder;
using AnyShop.Modules.Orders.Application.Repairs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Online;

/// <summary>What visitors without an account can do. Every one of them has a limit for bots.</summary>
internal sealed class WebShopEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        var shop = api.MapGroup("/web-shop").AllowAnonymous();
        shop.MapGet("/goes-with", async (Guid[]? variant, IQueryHandler<GetGoesWithQuery, IReadOnlyList<Guid>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetGoesWithQuery(variant ?? []), ct)).ToOk()).RequireRateLimiting(RateLimits.Read);
        shop.MapPost("/cart", async (QuoteCartQuery query, HttpContext context, IQueryHandler<QuoteCartQuery, CartResponse> handler, CancellationToken ct) =>
            // Whatever the browser says about itself does not count.
            (await handler.HandleAsync(query with { Visitor = NetworkOf(context.Connection.RemoteIpAddress) }, ct)).ToOk())
            .RequireRateLimiting(RateLimits.Read);
        shop.MapPost("/orders", async (
            PlaceOrderCommand command, HttpContext context, ICommandHandler<PlaceOrderCommand, SaveOutcome> handler,
            IQueryHandler<TrackOrderQuery, TrackedOrderResponse> orders, CancellationToken ct) =>
            await (await handler.HandleAsync(command with { Visitor = NetworkOf(context.Connection.RemoteIpAddress) }, ct)).ToSavedAsync(
                () => orders.HandleAsync(new TrackOrderQuery(command.TrackingToken), ct), "/api/web-shop/orders/track"))
            .RequireRateLimiting(RateLimits.Order);

        // The secret is in the body, so it never reaches a log of addresses.
        shop.MapPost("/orders/track", async (
            TrackOrderQuery query, IQueryHandler<TrackOrderQuery, TrackedOrderResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(query, ct)).ToOk())
            .RequireRateLimiting(RateLimits.Read);
        shop.MapPost("/repairs/track", async (TrackRepairQuery query, IQueryHandler<TrackRepairQuery, TrackedRepair> handler, CancellationToken ct) => (await handler.HandleAsync(query, ct)).ToOk())
            .RequireRateLimiting(RateLimits.Read);
        shop.MapPost("/repairs/answer", async (AnswerRepairCommand command, ICommandHandler<AnswerRepairCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Order);
        shop.MapPost("/orders/find", async (
            FindTrackingCommand command, ICommandHandler<FindTrackingCommand, string> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Guess);
        shop.MapPost("/orders/cancel", async (
            CancelByCustomerCommand command, ICommandHandler<CancelByCustomerCommand, string> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Order);
        shop.MapPost("/orders/pay", async (TokenBody body, HttpContext context, ICommandHandler<PayOnlineCommand, Uri> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new PayOnlineCommand(body.Token, context.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1"), ct)).ToOk())
            .RequireRateLimiting(RateLimits.Order);
        shop.MapPost("/orders/check-payment", async (CheckPaymentCommand command, ICommandHandler<CheckPaymentCommand, string> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Order);
    }

    /// <summary>One connection has many IPv6 addresses, but only one network.</summary>
    private static string NetworkOf(IPAddress? address) =>
        address is null ? "" : address is { AddressFamily: AddressFamily.InterNetworkV6, IsIPv4MappedToIPv6: false } ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8)) : address.MapToIPv4().ToString();

    private sealed record TokenBody(string? Token);
}
