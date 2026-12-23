using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Payments.Application.CashShifts;
using AnyShop.Modules.Payments.Application.CashShifts.CloseCashShift;
using AnyShop.Modules.Payments.Application.CashShifts.GetCashShift;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Payments.Presentation.CashShifts;

internal sealed class CloseCashShiftEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/cash-shifts/{id:guid}/close", async (
            Guid id, Request request, ICommandHandler<CloseCashShiftCommand, Guid> handler,
            IQueryHandler<GetCashShiftQuery, CashShiftResponse> shifts, CancellationToken ct) =>
        {
            var closed = await handler.HandleAsync(new CloseCashShiftCommand(id, request.CountedCash, request.Note), ct);
            return closed.IsSuccess ? (await shifts.HandleAsync(new GetCashShiftQuery(id), ct)).ToOk() : ApiResults.Problem(closed.Error);
        });

    private sealed record Request(decimal? CountedCash, string? Note);
}
