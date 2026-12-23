using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.CounterSales.ScanCode;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.CounterSales;

internal sealed class ScanCodeEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/counter-sales/scan", async (
            string? code, Guid locationId, IQueryHandler<ScanCodeQuery, ScanResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ScanCodeQuery(code, locationId), ct)).ToOk());
}
