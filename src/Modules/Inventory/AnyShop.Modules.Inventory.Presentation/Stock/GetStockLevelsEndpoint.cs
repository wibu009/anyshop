using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Stock;

internal sealed class GetStockLevelsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/stock-levels", async (
            IQueryHandler<GetStockLevelsQuery, IReadOnlyList<StockLevelResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetStockLevelsQuery(), ct)).ToOk());
}
