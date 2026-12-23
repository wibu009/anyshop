using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Orders.GetOrders;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Orders;

internal sealed class GetOrdersEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/orders", async (
            Guid? before, IQueryHandler<GetOrdersQuery, IReadOnlyList<OrderSummaryResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetOrdersQuery(before), ct)).ToOk());
}
