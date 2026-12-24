using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Units;
using AnyShop.Modules.Inventory.Application.Units.GetUnits;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Units;

internal sealed class GetUnitsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/stock-units", async (
            Guid? variantId, bool? inStock, Guid? before, string? serial, IQueryHandler<GetUnitsQuery, IReadOnlyList<UnitResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetUnitsQuery(variantId, inStock ?? false, before, serial), ct)).ToOk());
}
