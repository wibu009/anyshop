using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Stock.GetStockMovements;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Stock;

internal sealed class GetStockMovementsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/stock-movements", async (
            Guid? variantId, long? before,
            IQueryHandler<GetStockMovementsQuery, IReadOnlyList<MovementResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetStockMovementsQuery(variantId, before), ct)).ToOk());
}
