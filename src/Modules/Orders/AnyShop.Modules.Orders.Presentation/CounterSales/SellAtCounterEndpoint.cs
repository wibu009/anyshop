using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.CounterSales.SellAtCounter;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.CounterSales;

internal sealed class SellAtCounterEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/counter-sales", async (
            SellAtCounterCommand command, ICommandHandler<SellAtCounterCommand, SaveOutcome> handler,
            IQueryHandler<GetOrderQuery, OrderResponse> orders, CancellationToken ct) =>
            await (await handler.HandleAsync(command, ct)).ToSavedAsync(
                () => orders.HandleAsync(new GetOrderQuery(command.Id), ct), $"/api/orders/{command.Id}"));
}
