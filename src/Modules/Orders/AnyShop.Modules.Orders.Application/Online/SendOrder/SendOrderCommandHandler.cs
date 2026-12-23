using AnyShop.Common.Application;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.SendOrder;

internal sealed class SendOrderCommandHandler(OnlineDesk desk, IOnlineOrderRepository online, ICurrentActor currentActor, TimeProvider clock)
    : ICommandHandler<SendOrderCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(SendOrderCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var carrier = checks.Text(command.Carrier, "carrier", "The carrier", 100);
        var trackingCode = checks.OptionalText(command.TrackingCode, "trackingCode", "The tracking code", 100);
        if (checks.Error is { } error)
        {
            return error;
        }

        var locked = await desk.LockAsync(command.OrderId, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        if (await online.FindShipmentAsync(command.Id, ct) is { } existing)
        {
            return (existing.OrderId, existing.Carrier, existing.TrackingCode) == (command.OrderId, carrier, trackingCode)
                ? command.OrderId : RequestFingerprint.Reused;
        }

        var order = locked.Value;
        if (order.Delivery != DeliveryMethod.Delivery)
        {
            return OnlineOrderErrors.ForPickup;
        }

        var due = await desk.GetDueAsync(order, ct);
        var handedOver = order.HandToCarrier(due);
        if (!handedOver.IsSuccess)
        {
            return handedOver.Error;
        }

        var taken = await desk.TakeOutAsync(order, ct);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        online.Add(Shipment.Send(command.Id, order.Id, carrier, trackingCode, due, currentActor.Get(), clock.GetUtcNow()));
        return order.Id;
    }
}
