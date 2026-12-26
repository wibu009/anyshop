using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Prices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Prices;

internal sealed class PriceEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/products/{id:guid}/prices", async (Guid id, IQueryHandler<GetSpecialPricesQuery, IReadOnlyList<SpecialPriceResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSpecialPricesQuery(id), ct)).ToOk());
        api.MapPut("/products/{id:guid}/prices", async (Guid id, PricesBody body, ICommandHandler<SavePricesCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new SavePricesCommand(id, body.Prices), ct)).ToNoContent());
        api.MapGet("/shelf-prices", async (Guid locationId, IQueryHandler<GetShelfPricesQuery, IReadOnlyList<ShelfPrice>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetShelfPricesQuery(locationId), ct)).ToOk());
    }

    private sealed record PricesBody(List<PriceInput>? Prices);
}
