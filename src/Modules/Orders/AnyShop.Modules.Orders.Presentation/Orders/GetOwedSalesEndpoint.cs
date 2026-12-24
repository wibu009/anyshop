using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Orders.GetOwedSales;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Orders;

internal sealed class GetOwedSalesEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/orders/owed", async (IQueryHandler<GetOwedSalesQuery, IReadOnlyList<OwedSale>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetOwedSalesQuery(), ct)).ToOk());
}
