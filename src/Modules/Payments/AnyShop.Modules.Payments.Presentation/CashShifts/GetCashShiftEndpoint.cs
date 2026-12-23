using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Payments.Application.CashShifts;
using AnyShop.Modules.Payments.Application.CashShifts.GetCashShift;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Payments.Presentation.CashShifts;

internal sealed class GetCashShiftEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/cash-shifts/{id:guid}", async (
            Guid id, IQueryHandler<GetCashShiftQuery, CashShiftResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCashShiftQuery(id), ct)).ToOk());
}
