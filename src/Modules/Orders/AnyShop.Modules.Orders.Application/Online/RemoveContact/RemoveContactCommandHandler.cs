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

    public async Task<Result<Guid>> HandleAsync(RemoveContactCommand command, CancellationToken ct)
    {
        var order = await desk.LockAsync(command.OrderId, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        if (order.Value.Status == OrderStatus.Confirmed)
        {
            return StillOpen;
        }

        (await online.FindContactAsync(command.OrderId, ct))!.Remove(clock.GetUtcNow());
        await refunds.ForgetDestinationsAsync(command.OrderId, ct);
        audit.Record(new AuditEvent("contact.removed", "Order", command.OrderId.ToString(), $"Removed the personal details of order {order.Value.Number}"));
        return command.OrderId;
    }
}
