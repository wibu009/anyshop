using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Products.AddVariants;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Products;

internal sealed class AddVariantsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/products/{id:guid}/variants", async (
            Guid id, Request request, ICommandHandler<AddVariantsCommand, ProductResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new AddVariantsCommand(id, request.Options, request.Price), ct)).ToOk());

    private sealed record Request(Dictionary<string, List<string>>? Options, decimal? Price);
}
