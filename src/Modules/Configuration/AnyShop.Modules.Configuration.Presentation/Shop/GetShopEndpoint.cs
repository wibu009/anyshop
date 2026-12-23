using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Shop.GetShop;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Shop;

internal sealed class GetShopEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/shop", async (IQueryHandler<GetShopQuery, ShopResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetShopQuery(), ct)).ToOk());
}
