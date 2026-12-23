using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Products.CreateProduct;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Products;

internal sealed class CreateProductEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/products", async (
            CreateProductCommand command, ICommandHandler<CreateProductCommand, ProductResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToCreated(product => $"/api/products/{product.Id}"));
}
