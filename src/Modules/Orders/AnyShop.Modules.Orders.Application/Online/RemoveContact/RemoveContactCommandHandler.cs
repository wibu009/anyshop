using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.RemoveContact;

internal sealed class RemoveContactCommandHandler(
    OnlineDesk desk, IOnlineOrderRepository online, ITransferRefunds refunds, IAuditLog audit, TimeProvider clock) : ICommandHandler<RemoveContactCommand, Guid>
{
    private static readonly Error StillOpen = Error.Conflict("order_open", "This order is still open, so the shop needs the details. Finish or cancel it first.");

    private static readonly Error StillOwed = Error.Conflict("refund_open", "The shop still owes this customer money, so it needs the details. Pay it back first.");

    public async Task<Result<Guid>> HandleAsync(RemoveContactCommand command, CancellationToken ct)
    {
        var order = await desk.LockAnyAsync(command.OrderId, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        if (order.Value.Status == OrderStatus.Confirmed)
        {
            return StillOpen;
        }

        if (order.Value.Owed > 0 || (await refunds.GetAsync(command.OrderId, ct)).Any(r => r.Status == "Waiting"))
        {
            return StillOwed;
        }

        // A counter sale has none, but maybe the bank account of a refund.
        (await online.FindContactAsync(command.OrderId, ct))?.Remove(clock.GetUtcNow());
        foreach (var shipment in await online.GetShipmentsAsync(command.OrderId, ct))
        {
            shipment.Forget();
        }

        foreach (var step in await online.GetStepsAsync(command.OrderId, ct))
        {
            step.Forget();
        }

        order.Value.ForgetCancelReason();
        await refunds.ForgetCustomerAsync(command.OrderId, ct);
        audit.Record(new AuditEvent("contact.removed", "Order", command.OrderId.ToString(), $"Removed the personal details of order {order.Value.Number}"));
        return command.OrderId;
    }
}
