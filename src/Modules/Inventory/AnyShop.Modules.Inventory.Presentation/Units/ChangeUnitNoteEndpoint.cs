using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Units;
using AnyShop.Modules.Inventory.Application.Units.ChangeUnitNote;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Units;

internal sealed class ChangeUnitNoteEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPut("/stock-units/{id:guid}/note", async (
            Guid id, Request request, ICommandHandler<ChangeUnitNoteCommand, UnitResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ChangeUnitNoteCommand(id, request.Note), ct)).ToOk());

    private sealed record Request(string? Note);
}
