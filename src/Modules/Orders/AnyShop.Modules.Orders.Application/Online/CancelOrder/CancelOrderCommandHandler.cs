using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;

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

        var order = await desk.LockAsync(command.Id, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        var cancelled = await desk.CancelAsync(order.Value, reason, ct);
        if (!cancelled.IsSuccess)
        {
            return cancelled.Error;
        }

        audit.Record(new AuditEvent("order.cancelled", "Order", order.Value.Id.ToString(), $"Cancelled the order {order.Value.Number}: {reason}"));
        return order.Value.Id;
    }
}
