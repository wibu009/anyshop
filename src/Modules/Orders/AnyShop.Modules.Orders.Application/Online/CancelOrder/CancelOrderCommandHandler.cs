using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Online.CancelOrder;

internal sealed class CancelOrderCommandHandler(OnlineDesk desk, IAuditLog audit) : ICommandHandler<CancelOrderCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CancelOrderCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var reason = checks.Text(command.Reason, "reason", "The reason", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        var order = await desk.LockOwnAsync(command.Id, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        // The answer to the first click got lost.
        if (order.Value.Status == OrderStatus.Cancelled)
        {
            return order.Value.Id;
        }

        var cancelled = await desk.CancelAsync(order.Value, reason, ct);
        if (!cancelled.IsSuccess)
        {
            return cancelled.Error;
        }

        // The reason stays with the order, where it can be removed. The log keeps everything forever.
        audit.Record(new AuditEvent("order.cancelled", "Order", order.Value.Id.ToString(), $"Cancelled the order {order.Value.Number}"));
        return order.Value.Id;
    }
}
