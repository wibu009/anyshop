using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.RecordTransfer;

/// <summary>
/// Counts what really arrived. Too little leaves the order partly paid; too much, or money for a cancelled order, is
/// kept as money that the shop owes the customer (rule 6.4).
/// </summary>
internal sealed class RecordTransferCommandHandler(OnlineDesk desk, IPayments payments, Currency currency) : ICommandHandler<RecordTransferCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RecordTransferCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        currency.CheckUnitAmount(checks, command.Amount, "amount", "The amount");
        checks.That(command.Amount is null or > 0, "amount", "Enter the amount that arrived.");
        var reference = checks.OptionalText(command.Reference, "reference", "The reference", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        var order = await desk.LockAsync(command.OrderId, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        var balance = await payments.RecordTransferAsync(command.Id, command.OrderId, command.Amount!.Value, reference, ct);
        if (!balance.IsSuccess)
        {
            return balance.Error;
        }

        order.Value.UpdatePaymentStatus(balance.Value.Paid, balance.Value.Refunded);
        return order.Value.Id;
    }
}
