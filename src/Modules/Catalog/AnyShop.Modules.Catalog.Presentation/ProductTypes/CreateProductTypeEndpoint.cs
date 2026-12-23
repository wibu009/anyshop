using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.ProductTypes.CreateProductType;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.ProductTypes;

internal sealed class CreateProductTypeEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/product-types", async (
            CreateProductTypeCommand command, ICommandHandler<CreateProductTypeCommand, ProductTypeResponse> handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToCreated(type => $"/api/product-types/{type.Id}"));
}
