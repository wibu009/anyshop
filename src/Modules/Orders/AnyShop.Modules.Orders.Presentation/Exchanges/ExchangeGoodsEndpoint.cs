using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Exchanges.ExchangeGoods;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Exchanges;

/// <summary>Answers with the new order.</summary>
internal sealed class ExchangeGoodsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/exchanges", async (
            ExchangeGoodsCommand command, ICommandHandler<ExchangeGoodsCommand, SaveOutcome> handler,
            IQueryHandler<GetOrderQuery, OrderResponse> orders, CancellationToken ct) =>
            await (await handler.HandleAsync(command, ct)).ToSavedAsync(
                () => orders.HandleAsync(new GetOrderQuery(command.Id), ct), $"/api/orders/{command.Id}"));
}
