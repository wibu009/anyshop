using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Offline.DecideTill;
using AnyShop.Modules.Orders.Application.Offline.GetOfflineSales;
using AnyShop.Modules.Orders.Application.Offline.GetPriceList;
using AnyShop.Modules.Orders.Application.Offline.GetTills;
using AnyShop.Modules.Orders.Application.Offline.RequestTill;
using AnyShop.Modules.Orders.Application.Offline.ReviewSale;
using AnyShop.Modules.Orders.Application.Offline.SyncSale;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Offline;

internal sealed class OfflineEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/offline-tills", async (IQueryHandler<GetTillsQuery, IReadOnlyList<TillResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetTillsQuery(), ct)).ToOk());
        api.MapPost("/offline-tills", async (RequestTillCommand command, ICommandHandler<RequestTillCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapGet("/offline-tills/{id:guid}/price-list", async (Guid id, IQueryHandler<GetPriceListQuery, TillState> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPriceListQuery(id), ct)).ToOk());
        api.MapPost("/offline-tills/{id:guid}/allow", async (Guid id, ICommandHandler<AllowTillCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new AllowTillCommand(id), ct)).ToNoContent());
        api.MapPost("/offline-tills/{id:guid}/block", async (Guid id, ICommandHandler<BlockTillCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new BlockTillCommand(id), ct)).ToNoContent());

        api.MapPost("/offline-sales", async (SyncSaleCommand command, ICommandHandler<SyncSaleCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapGet("/offline-sales", async (bool? open, IQueryHandler<GetOfflineSalesQuery, IReadOnlyList<OfflineSaleResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetOfflineSalesQuery(open ?? false), ct)).ToOk());
        api.MapPost("/offline-sales/{id:guid}/review", async (
            Guid id, ReviewBody body, ICommandHandler<ReviewSaleCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReviewSaleCommand(id, body.IsReal, body.Note), ct)).ToNoContent());
    }

    private sealed record ReviewBody(bool IsReal, string? Note);
}
