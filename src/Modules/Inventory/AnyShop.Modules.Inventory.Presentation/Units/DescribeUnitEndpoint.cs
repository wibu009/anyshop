using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Units;
using AnyShop.Modules.Inventory.Application.Units.DescribeUnit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Units;

internal sealed class DescribeUnitEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPut("/stock-units/{id:guid}", async (
            Guid id, Request request, ICommandHandler<DescribeUnitCommand, UnitResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new DescribeUnitCommand(id, request.Price, request.Note), ct)).ToOk());

    private sealed record Request(decimal? Price, string? Note);
}
