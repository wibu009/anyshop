using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Reports.GetStockReport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Reports;

internal sealed class StockReportEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/reports/stock", async (Guid? locationId, IQueryHandler<GetStockReportQuery, StockReport> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetStockReportQuery(locationId), ct)).ToOk());
}
