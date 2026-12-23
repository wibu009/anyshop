using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Products.ArchiveVariant;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Products;

internal sealed class ArchiveVariantEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapPost("/variants/{id:guid}/archive", (
            Guid id, ICommandHandler<ArchiveVariantCommand, VariantResponse> handler, CancellationToken ct) => SetAsync(id, true, handler, ct));
        api.MapPost("/variants/{id:guid}/restore", (
            Guid id, ICommandHandler<ArchiveVariantCommand, VariantResponse> handler, CancellationToken ct) => SetAsync(id, false, handler, ct));
    }

    private static async Task<IResult> SetAsync(
        Guid id, bool isArchived, ICommandHandler<ArchiveVariantCommand, VariantResponse> handler, CancellationToken ct) =>
        (await handler.HandleAsync(new ArchiveVariantCommand(id, isArchived), ct)).ToOk();
}
