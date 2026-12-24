using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.RefundOnline;

internal sealed class RefundOnlineCommandHandler(OnlineDesk desk, IGatewayPayments gateway, Currency currency) : ICommandHandler<RefundOnlineCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RefundOnlineCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        currency.CheckUnitAmount(checks, command.Amount, "amount", "The amount");
        checks.That(command.Amount is null or > 0, "amount", "Enter the amount to pay back.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var order = await desk.LockAsync(await gateway.FindOrderAsync(command.PaymentId, ct) ?? Guid.Empty, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        var requested = await gateway.RequestRefundAsync(command.Id, command.PaymentId, command.Amount!.Value, order.Value.Owed, ct);
        return requested.IsSuccess ? order.Value.Id : requested.Error;
    }
}

internal sealed class DecideOnlineRefundCommandHandler(OnlineDesk desk, IGatewayPayments gateway, OrderDebt debt) : ICommandHandler<DecideOnlineRefundCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DecideOnlineRefundCommand command, CancellationToken ct)
    {
        var order = await desk.LockAsync((await gateway.FindRefundAsync(command.Id, ct))?.OrderId ?? Guid.Empty, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        var decided = await gateway.DecideRefundAsync(command.Id, command.IsPaidBack, ct);
        if (!decided.IsSuccess)
        {
            return decided.Error;
        }

        await debt.UpdateAsync(order.Value, ct);
        return order.Value.Id;
    }
}
