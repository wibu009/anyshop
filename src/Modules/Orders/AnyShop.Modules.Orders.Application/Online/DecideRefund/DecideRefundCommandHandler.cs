using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.DecideRefund;

internal sealed class DecideRefundCommandHandler(OnlineDesk desk, ITransferRefunds refunds) : ICommandHandler<DecideRefundCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DecideRefundCommand command, CancellationToken ct)
    {
        var request = await refunds.FindAsync(command.Id, ct);
        var order = await desk.LockAsync(request?.OrderId ?? Guid.Empty, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        if (!command.Approve)
        {
            var rejected = await refunds.RejectAsync(command.Id, ct);
            return rejected.IsSuccess ? order.Value.Id : rejected.Error;
        }

        var balance = await refunds.ApproveAsync(command.Id, ct);
        if (!balance.IsSuccess)
        {
            return balance.Error;
        }

        order.Value.UpdatePaymentStatus(balance.Value.Paid, balance.Value.Refunded);
        return order.Value.Id;
    }
}
