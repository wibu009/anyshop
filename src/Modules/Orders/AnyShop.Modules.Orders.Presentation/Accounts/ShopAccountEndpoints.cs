using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Accounts;
using AnyShop.Modules.Orders.Application.Reviews;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Accounts;

/// <summary>
/// The account of a customer in the web shop, and reviews. The cookie says whose it is. Every change is a POST with JSON, which
/// another site cannot send with it.
/// </summary>
internal sealed class ShopAccountEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        var shop = api.MapGroup("/web-shop").AllowAnonymous();
        shop.MapGet("/account", async (HttpContext context, IQueryHandler<GetShopAccountQuery, ShopAccountState> handler, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return (await handler.HandleAsync(new GetShopAccountQuery(), ct)).ToOk();
        }).RequireRateLimiting(RateLimits.Read);
        shop.MapPost("/account/code", async (AskForSignInCodeCommand command, ICommandHandler<AskForSignInCodeCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Guess);
        shop.MapPost("/account/sign-in", async (SignInWithCodeCommand command, ICommandHandler<SignInWithCodeCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Guess);
        shop.MapPost("/account/sign-out", async (SignOutOfShopCommand command, ICommandHandler<SignOutOfShopCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Order);
        shop.MapPost("/account/profile", async (SaveShopProfileCommand command, ICommandHandler<SaveShopProfileCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Order);
        shop.MapPost("/account/addresses", async (SaveShopAddressCommand command, ICommandHandler<SaveShopAddressCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Order);
        shop.MapPost("/account/addresses/remove", async (RemoveShopAddressCommand command, ICommandHandler<RemoveShopAddressCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Order);
        shop.MapPost("/account/wishes", async (SaveWishesCommand command, ICommandHandler<SaveWishesCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Read);
        shop.MapPost("/account/claim", async (ClaimOrderCommand command, ICommandHandler<ClaimOrderCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Order);
        shop.MapPost("/account/open", async (OpenOwnOrderCommand command, ICommandHandler<OpenOwnOrderCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Read);
        shop.MapPost("/account/card", async (MakeConnectCodeCommand command, ICommandHandler<MakeConnectCodeCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToOk())
            .RequireRateLimiting(RateLimits.Order);
        shop.MapPost("/account/remove", async (RemoveShopAccountCommand command, ICommandHandler<RemoveShopAccountCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Order);
        shop.MapGet("/reviews", async (Guid product, int? page, IQueryHandler<GetReviewsQuery, ReviewsResponse> handler, CancellationToken ct) => (await handler.HandleAsync(new GetReviewsQuery(product, page ?? 1), ct)).ToOk())
            .RequireRateLimiting(RateLimits.Read);
        shop.MapPost("/reviews", async (WriteReviewCommand command, ICommandHandler<WriteReviewCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent())
            .RequireRateLimiting(RateLimits.Order);

        // For the staff.
        api.MapPost("/customers/{id:guid}/account", async (Guid id, CodeBody body, ICommandHandler<ConnectAccountCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ConnectAccountCommand(id, body.Code), ct)).ToNoContent());
        api.MapPost("/customers/{id:guid}/account/remove", async (Guid id, ICommandHandler<DisconnectAccountCommand, Guid> handler, CancellationToken ct) => (await handler.HandleAsync(new DisconnectAccountCommand(id), ct)).ToNoContent());
        api.MapGet("/reviews", async (bool? waiting, IQueryHandler<GetReviewsToReadQuery, IReadOnlyList<ReviewToRead>> handler, CancellationToken ct) => (await handler.HandleAsync(new GetReviewsToReadQuery(waiting == true), ct)).ToOk());
        api.MapPost("/reviews/{id:guid}/decide", async (Guid id, DecisionBody body, ICommandHandler<DecideReviewCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new DecideReviewCommand(id, body.IsApproved, body.WrittenAt), ct)).ToNoContent());
    }

    private sealed record CodeBody(string? Code);

    private sealed record DecisionBody(bool IsApproved, DateTimeOffset? WrittenAt);
}
