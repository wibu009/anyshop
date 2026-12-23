using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.CounterSales;

internal sealed class QuoteSaleEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/counter-sales/quote", async (
            QuoteSaleQuery query, IQueryHandler<QuoteSaleQuery, QuoteResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(query, ct)).ToOk());
}
