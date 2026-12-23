using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Products.GetProducts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Products;

internal sealed class GetProductsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/products", async (
            IQueryHandler<GetProductsQuery, IReadOnlyList<ProductResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetProductsQuery(), ct)).ToOk());
}
