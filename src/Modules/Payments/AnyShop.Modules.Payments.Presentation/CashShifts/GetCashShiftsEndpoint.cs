using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Payments.Application.CashShifts.GetCashShifts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Payments.Presentation.CashShifts;

internal sealed class GetCashShiftsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/cash-shifts", async (
            bool? open, Guid? before, IQueryHandler<GetCashShiftsQuery, IReadOnlyList<CashShiftSummaryResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCashShiftsQuery(open ?? false, before), ct)).ToOk());
}
