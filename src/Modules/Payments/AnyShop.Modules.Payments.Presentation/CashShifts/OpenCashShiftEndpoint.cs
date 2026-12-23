using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Payments.Application.CashShifts;
using AnyShop.Modules.Payments.Application.CashShifts.GetCashShift;
using AnyShop.Modules.Payments.Application.CashShifts.OpenCashShift;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Payments.Presentation.CashShifts;

internal sealed class OpenCashShiftEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/cash-shifts", async (
            OpenCashShiftCommand command, ICommandHandler<OpenCashShiftCommand, SaveOutcome> handler,
            IQueryHandler<GetCashShiftQuery, CashShiftResponse> shifts, CancellationToken ct) =>
            await (await handler.HandleAsync(command, ct)).ToSavedAsync(
                () => shifts.HandleAsync(new GetCashShiftQuery(command.Id), ct), $"/api/cash-shifts/{command.Id}"));
}
