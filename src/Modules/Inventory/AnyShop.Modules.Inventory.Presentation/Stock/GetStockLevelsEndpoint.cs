using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Stock;
using AnyShop.Modules.Inventory.Application.Stock.GetBatches;
using AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Stock;

internal sealed class GetStockLevelsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/stock-batches", async (Guid? variantId, int? days, string? code, bool? empty, IQueryHandler<GetBatchesQuery, IReadOnlyList<BatchResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetBatchesQuery(variantId, days, code, empty == true), ct)).ToOk());
        api.MapGet("/stock-batches/{id:guid}/orders", async (Guid id, int? skip, IQueryHandler<GetBatchOrdersQuery, BatchOrders> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetBatchOrdersQuery(id, skip ?? 0), ct)).ToOk());
        api.MapPut("/stock-batches/{id:guid}", async (Guid id, BatchBody body, ICommandHandler<CorrectBatchCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CorrectBatchCommand(id, body.Code, body.ExpiresOn), ct)).ToNoContent());
        api.MapGet("/stock-levels", async (
            IQueryHandler<GetStockLevelsQuery, IReadOnlyList<StockLevelResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetStockLevelsQuery(), ct)).ToOk());
    }
}

internal sealed record BatchBody(string? Code, DateOnly? ExpiresOn);
