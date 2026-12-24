using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.RequestRefund;

internal sealed class RequestRefundCommandHandler(OnlineDesk desk, ITransferRefunds refunds, ICurrentAccess access, Currency currency)
    : ICommandHandler<RequestRefundCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RequestRefundCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        currency.CheckUnitAmount(checks, command.Amount, "amount", "The amount");
        checks.That(command.Amount is null or > 0, "amount", "Enter the amount to pay back.");
        var destination = checks.Text(command.Destination, "destination", "The bank account of the customer", 300);
        if (checks.Error is { } error)
        {
            return error;
        }

        var order = await desk.LockAnyAsync(command.OrderId, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        if (order.Value.Channel == OrderChannel.Online && !access.Get().Has(Permission.ConfirmPayments))
        {
            return AccessErrors.NotAllowed;
        }

        var requested = await refunds.RequestAsync(command.Id, command.OrderId, command.Amount!.Value, destination,
            order.Value.Owed, ct);
        return requested.IsSuccess ? command.OrderId : requested.Error;
    }
}
