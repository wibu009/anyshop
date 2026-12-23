using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Units;
using AnyShop.Modules.Inventory.Application.Units.ChangeUnitPrice;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Units;

internal sealed class ChangeUnitPriceEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPut("/stock-units/{id:guid}/price", async (
            Guid id, Request request, ICommandHandler<ChangeUnitPriceCommand, UnitResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ChangeUnitPriceCommand(id, request.Price), ct)).ToOk());

    private sealed record Request(decimal? Price);
}
