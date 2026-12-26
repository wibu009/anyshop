using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Marketplaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Marketplaces;

/// <summary>The shops at Shopee and TikTok Shop that share their stock with this one.</summary>
internal sealed class MarketplaceEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/marketplaces", async (IQueryHandler<GetMarketplacesQuery, MarketplacesResponse> handler, CancellationToken ct) => (await handler.HandleAsync(new GetMarketplacesQuery(), ct)).ToOk());
        api.MapPost("/marketplaces", async (PrepareMarketplaceCommand command, ICommandHandler<PrepareMarketplaceCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToOk());
        api.MapPost("/marketplaces/{id:guid}/consent", async (Guid id, ICommandHandler<AskForConsentCommand, string> handler, CancellationToken ct) => (await handler.HandleAsync(new AskForConsentCommand(id), ct)).ToOk());
        api.MapPost("/marketplaces/{id:guid}/open", async (Guid id, OpenBody body, ICommandHandler<OpenMarketplaceCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new OpenMarketplaceCommand(id, body.Code, body.ShopNumber), ct)).ToNoContent());
        api.MapPut("/marketplaces/{id:guid}/keep-back", async (Guid id, KeepBackBody body, ICommandHandler<KeepBackCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new KeepBackCommand(id, body.KeepBack), ct)).ToNoContent());
        api.MapPost("/marketplaces/{id:guid}/read-again", async (Guid id, ICommandHandler<ReadAgainCommand, Guid> handler, CancellationToken ct) => (await handler.HandleAsync(new ReadAgainCommand(id), ct)).ToNoContent());
        api.MapPost("/marketplaces/{id:guid}/remove", async (Guid id, ICommandHandler<DisconnectMarketplaceCommand, Guid> handler, CancellationToken ct) => (await handler.HandleAsync(new DisconnectMarketplaceCommand(id), ct)).ToNoContent());
        api.MapPost("/marketplaces/{id:guid}/orders/{number}/dismiss", async (Guid id, string number, ICommandHandler<DismissMarketplaceOrderCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new DismissMarketplaceOrderCommand(id, number), ct)).ToNoContent());
        api.MapGet("/marketplaces/{id:guid}/listings", async (Guid id, string? show, string? search, IQueryHandler<GetMarketplaceListingsQuery, IReadOnlyList<ListingResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetMarketplaceListingsQuery(id, show, search), ct)).ToOk());
        api.MapPut("/marketplaces/{id:guid}/listings/{listingId:guid}", async (Guid id, Guid listingId, LinkBody body, ICommandHandler<LinkListingCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new LinkListingCommand(id, listingId, body.VariantId), ct)).ToNoContent());
    }

    private sealed record OpenBody(string? Code, string? ShopNumber);

    private sealed record KeepBackBody(decimal? KeepBack);

    private sealed record LinkBody(Guid? VariantId);
}
