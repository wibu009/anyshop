using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Making;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Making;

internal sealed class MakingEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/making", async (Guid locationId, IQueryHandler<GetToMakeQuery, IReadOnlyList<ToMake>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetToMakeQuery(locationId), ct)).ToOk());
        api.MapPost("/making/{id:guid}/made", async (Guid id, ICommandHandler<MarkMadeCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new MarkMadeCommand(id, IsMade: true), ct)).ToNoContent());
        api.MapPost("/making/{id:guid}/not-made", async (Guid id, ICommandHandler<MarkMadeCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new MarkMadeCommand(id, IsMade: false), ct)).ToNoContent());
    }
}
