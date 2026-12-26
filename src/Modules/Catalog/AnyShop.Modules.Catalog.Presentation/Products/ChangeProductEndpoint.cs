using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Products.ChangeProduct;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Products;

internal sealed class ChangeProductEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPut("/products/{id:guid}", async (
            Guid id, ChangeRequest body, ICommandHandler<ChangeProductCommand, ProductResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ChangeProductCommand(id, body.Name, body.Description, body.IsOnline, body.ImageIds, body.CategoryId, body.PreorderMost, body.ExpectedOn), ct)).ToOk());

    private sealed record ChangeRequest(string? Name, string? Description, bool IsOnline, List<Guid>? ImageIds, Guid? CategoryId, decimal? PreorderMost, DateOnly? ExpectedOn);
}
