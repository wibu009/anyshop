using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Stock.GetBatches;
using AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Stock;

internal sealed class GetStockLevelsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/stock-batches", async (Guid? variantId, int? days, IQueryHandler<GetBatchesQuery, IReadOnlyList<BatchResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetBatchesQuery(variantId, days), ct)).ToOk());
        api.MapGet("/stock-batches/{id:guid}/orders", async (Guid id, IQueryHandler<GetBatchOrdersQuery, IReadOnlyList<BatchOrder>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetBatchOrdersQuery(id), ct)).ToOk());
        api.MapGet("/stock-levels", async (
            IQueryHandler<GetStockLevelsQuery, IReadOnlyList<StockLevelResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetStockLevelsQuery(), ct)).ToOk());
    }
}
