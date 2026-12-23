using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Suppliers;
using AnyShop.Modules.Inventory.Application.Suppliers.CreateSupplier;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Suppliers;

internal sealed class CreateSupplierEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/suppliers", async (
            CreateSupplierCommand command, ICommandHandler<CreateSupplierCommand, SupplierResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToCreated(supplier => $"/api/suppliers/{supplier.Id}"));
}
