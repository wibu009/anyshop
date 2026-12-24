using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Reports.GetSalesReport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Reports;

internal sealed class SalesReportEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/reports/sales", async (
            DateOnly? from, DateOnly? to, Guid? locationId, IQueryHandler<GetSalesReportQuery, SalesReport> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSalesReportQuery(from, to, locationId), ct)).ToOk());
}
