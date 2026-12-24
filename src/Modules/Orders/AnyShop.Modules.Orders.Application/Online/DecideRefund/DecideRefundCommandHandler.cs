using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.DecideRefund;

internal sealed class DecideRefundCommandHandler(OnlineDesk desk, ITransferRefunds refunds, OrderDebt debt) : ICommandHandler<DecideRefundCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DecideRefundCommand command, CancellationToken ct)
    {
        var request = await refunds.FindAsync(command.Id, ct);
        var order = await desk.LockAnyAsync(request?.OrderId ?? Guid.Empty, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        if (!command.Approve)
        {
            var rejected = await refunds.RejectAsync(command.Id, ct);
            return rejected.IsSuccess ? order.Value.Id : rejected.Error;
        }

        var balance = await refunds.ApproveAsync(command.Id, order.Value.Owed, ct);
        if (!balance.IsSuccess)
        {
            return balance.Error;
        }

        await debt.UpdateAsync(order.Value, ct);
        return order.Value.Id;
    }
}
