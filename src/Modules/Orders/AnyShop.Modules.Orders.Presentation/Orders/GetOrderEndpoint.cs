using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Orders;

internal sealed class GetOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/orders/{id:guid}", async (
            Guid id, IQueryHandler<GetOrderQuery, OrderResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetOrderQuery(id), ct)).ToOk());
}
