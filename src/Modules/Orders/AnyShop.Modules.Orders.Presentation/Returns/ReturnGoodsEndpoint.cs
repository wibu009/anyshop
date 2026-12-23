using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Returns.ReturnGoods;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Returns;

internal sealed class ReturnGoodsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/returns", async (
            ReturnGoodsCommand command, ICommandHandler<ReturnGoodsCommand, SaveOutcome> handler,
            IQueryHandler<GetOrderQuery, OrderResponse> orders, CancellationToken ct) =>
            await (await handler.HandleAsync(command, ct)).ToSavedAsync(
                () => orders.HandleAsync(new GetOrderQuery(command.OrderId), ct), $"/api/orders/{command.OrderId}"));
}
