using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Returns.QuoteReturn;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Returns;

internal sealed class QuoteReturnEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/returns/quote", async (
            QuoteReturnQuery query, IQueryHandler<QuoteReturnQuery, ReturnQuoteResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(query, ct)).ToOk());
}
