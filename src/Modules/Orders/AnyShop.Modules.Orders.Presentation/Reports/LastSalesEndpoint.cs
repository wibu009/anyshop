using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Reports.GetLastSales;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Reports;

internal sealed class LastSalesEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/reports/last-sales", async (
            Guid? locationId, IQueryHandler<GetLastSalesQuery, IReadOnlyList<LastSale>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetLastSalesQuery(locationId), ct)).ToOk());
}
