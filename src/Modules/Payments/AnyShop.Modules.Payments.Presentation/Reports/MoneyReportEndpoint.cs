using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Payments.Application.Reports.GetMoneyReport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Payments.Presentation.Reports;

internal sealed class MoneyReportEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/reports/money", async (
            DateOnly? from, DateOnly? to, Guid? locationId, IQueryHandler<GetMoneyReportQuery, MoneyReport> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetMoneyReportQuery(from, to, locationId), ct)).ToOk());
}
