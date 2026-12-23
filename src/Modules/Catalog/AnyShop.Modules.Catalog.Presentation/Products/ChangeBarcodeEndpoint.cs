using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Products.ChangeBarcode;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Products;

internal sealed class ChangeBarcodeEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPut("/variants/{id:guid}/barcode", async (
            Guid id, Request request, ICommandHandler<ChangeBarcodeCommand, VariantResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ChangeBarcodeCommand(id, request.Barcode), ct)).ToOk());

    private sealed record Request(string? Barcode);
}
