using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Suppliers;
using AnyShop.Modules.Inventory.Application.Suppliers.ChangeSupplier;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Suppliers;

internal sealed class ChangeSupplierEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPut("/suppliers/{id:guid}", async (
            Guid id, Request request, ICommandHandler<ChangeSupplierCommand, SupplierResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(
                new ChangeSupplierCommand(id, request.Name, request.Phone, request.Note, request.IsArchived), ct)).ToOk());

    private sealed record Request(string? Name, string? Phone, string? Note, bool IsArchived);
}
