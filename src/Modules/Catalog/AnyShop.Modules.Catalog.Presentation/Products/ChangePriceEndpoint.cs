using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Products.ChangePrice;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Products;

internal sealed class ChangePriceEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPut("/variants/{id:guid}/price", async (
            Guid id, Request request, ICommandHandler<ChangePriceCommand, VariantResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ChangePriceCommand(id, request.Price), ct)).ToOk());

    private sealed record Request(decimal? Price);
}
