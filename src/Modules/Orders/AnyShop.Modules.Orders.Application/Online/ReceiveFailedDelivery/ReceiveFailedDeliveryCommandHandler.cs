using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Returns;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Returns;

namespace AnyShop.Modules.Orders.Application.Online.ReceiveFailedDelivery;

internal sealed class ReceiveFailedDeliveryCommandHandler(OnlineDesk desk, OrderDebt debt, IAuditLog audit, ReturnDesk returnDesk, IReturnRepository returns, ISettings settings, TimeProvider clock)
    : ICommandHandler<ReceiveFailedDeliveryCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ReceiveFailedDeliveryCommand command, CancellationToken ct)
    {
        var locked = await desk.LockShipmentAsync(command.ShipmentId, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var (order, shipment) = locked.Value;
        var items = ReturnLineInput.ToItems(command.Lines!);
        var fingerprint = RequestFingerprint.Of(new { command.ShipmentId, Lines = items });
        if (await returns.FindAsync(command.Id, ct) is { } existing)
        {
            return existing.Fingerprint == fingerprint ? order.Id : RequestFingerprint.Reused;
        }

        if (shipment.Status != ShipmentStatus.Failed)
        {
            return OnlineOrderErrors.NotOnTheWay;
        }

        var quantities = items.GroupBy(i => i.OrderLineId).ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
        if (order.Lines.Any(l => quantities.GetValueOrDefault(l.Id) != l.Quantity))
        {
            return OnlineOrderErrors.MustComeBackComplete;
        }

        shipment.ComeBack(clock.GetUtcNow());
        order.Arrive(clock.GetUtcNow(), (await BusinessCalendar.LoadAsync(settings, ct)).EndAfter);
        var taken = await returnDesk.TakeBackAsync(order, command.Id, items, allowLate: true, fingerprint, [], ct);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        order.CancelAfterFailedDelivery($"The delivery failed: {shipment.FailureReason}", clock.GetUtcNow());
        await debt.UpdateAsync(order, ct);
        audit.Record(new AuditEvent("delivery.came_back", "Order", order.Id.ToString(), $"The goods of order {order.Number} came back from the carrier"));
        return order.Id;
    }
}
