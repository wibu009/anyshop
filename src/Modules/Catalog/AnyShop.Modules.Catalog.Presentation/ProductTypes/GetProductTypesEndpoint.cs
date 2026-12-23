using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.ProductTypes.GetProductTypes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.ProductTypes;

internal sealed class GetProductTypesEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/product-types", async (
            IQueryHandler<GetProductTypesQuery, IReadOnlyList<ProductTypeResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetProductTypesQuery(), ct)).ToOk());
}
