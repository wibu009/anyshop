using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Exchanges.QuoteExchange;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Exchanges;

internal sealed class QuoteExchangeEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/exchanges/quote", async (
            QuoteExchangeQuery query, IQueryHandler<QuoteExchangeQuery, ExchangeQuoteResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(query, ct)).ToOk());
}
