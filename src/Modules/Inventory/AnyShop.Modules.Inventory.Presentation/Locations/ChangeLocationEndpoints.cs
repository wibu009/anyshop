using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Locations.ChangeLocation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Locations;

internal sealed class ChangeLocationEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapPost("/locations", async (NewLocation body, ICommandHandler<SaveLocationCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new SaveLocationCommand(body.Id, body.Name, body.Address, body.Latitude, body.Longitude, IsNew: true), ct)).ToNoContent());
        api.MapPut("/locations/{id:guid}", async (Guid id, LocationBody body, ICommandHandler<SaveLocationCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new SaveLocationCommand(id, body.Name, body.Address, body.Latitude, body.Longitude, IsNew: false), ct)).ToNoContent());
        api.MapPost("/locations/{id:guid}/close", async (Guid id, ICommandHandler<CloseLocationCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CloseLocationCommand(id, IsClosed: true), ct)).ToNoContent());
        api.MapPost("/locations/{id:guid}/open", async (Guid id, ICommandHandler<CloseLocationCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CloseLocationCommand(id, IsClosed: false), ct)).ToNoContent());
    }

    private sealed record NewLocation(Guid Id, string? Name, string? Address, double? Latitude = null, double? Longitude = null);

    private sealed record LocationBody(string? Name, string? Address, double? Latitude = null, double? Longitude = null);
}
