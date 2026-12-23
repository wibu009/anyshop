using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Payments.Application.CashShifts;
using AnyShop.Modules.Payments.Application.CashShifts.GetCashShift;
using AnyShop.Modules.Payments.Application.CashShifts.MoveCash;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Payments.Presentation.CashShifts;

internal sealed class MoveCashEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/cash-movements", async (
            MoveCashCommand command, ICommandHandler<MoveCashCommand, SaveOutcome> handler,
            IQueryHandler<GetCashShiftQuery, CashShiftResponse> shifts, CancellationToken ct) =>
            await (await handler.HandleAsync(command, ct)).ToSavedAsync(
                () => shifts.HandleAsync(new GetCashShiftQuery(command.CashShiftId), ct), $"/api/cash-shifts/{command.CashShiftId}"));
}
