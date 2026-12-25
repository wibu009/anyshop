using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Products.ChangeWeight;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Products;

internal sealed class ChangeWeightEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPut("/variants/{id:guid}/weight", async (
            Guid id, Request request, ICommandHandler<ChangeWeightCommand, VariantResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ChangeWeightCommand(id, request.Weight), ct)).ToOk());

    private sealed record Request(int? Weight);
}
