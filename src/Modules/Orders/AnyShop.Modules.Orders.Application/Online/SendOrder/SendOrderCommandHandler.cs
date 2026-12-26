using AnyShop.Common.Application;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.SendOrder;

internal sealed class SendOrderCommandHandler(OnlineDesk desk, IOnlineOrderRepository online, DeliveryDates dates, IColleagues colleagues, ICurrentActor currentActor, TimeProvider clock)
    : ICommandHandler<SendOrderCommand, Guid>
{
    /// <summary>What customers read instead of the name of a carrier.</summary>
    public const string OwnDelivery = "Own delivery";

    internal const int MostDays = 90;

    public async Task<Result<Guid>> HandleAsync(SendOrderCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var isOwn = command.CourierId is not null;
        var carrier = isOwn ? OwnDelivery : checks.Text(command.Carrier, "carrier", "The carrier", 100);
        checks.That(isOwn || carrier != OwnDelivery, "carrier", "Choose who of the shop brings the goods.");
        var today = await dates.GetTodayAsync(ct);
        checks.That(command.ArriveUntil is null || (command.ArriveUntil >= today && command.ArriveUntil <= today.AddDays(MostDays)), "arriveUntil", "Choose a day from today on, at most 90 days ahead.");
        var trackingCode = checks.OptionalText(command.TrackingCode, "trackingCode", "The tracking code", 100);
        if (checks.Error is { } error)
        {
            return error;
        }

        var locked = await desk.LockOwnAsync(command.OrderId, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        if (await online.FindShipmentAsync(command.Id, ct) is { } existing)
        {
            return (existing.OrderId, existing.Carrier, existing.TrackingCode, existing.CourierId) == (command.OrderId, carrier, trackingCode, command.CourierId)
                ? command.OrderId : RequestFingerprint.Reused;
        }

        var order = locked.Value;
        if (order.Delivery != DeliveryMethod.Delivery)
        {
            return OnlineOrderErrors.ForPickup;
        }

        if (isOwn && (await colleagues.GetCouriersAsync(order.LocationId, ct)).All(c => c.Id != command.CourierId))
        {
            return Error.InvalidField("courierId", "This person may not deliver orders of this location.");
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

        online.Add(Shipment.Send(command.Id, order.Id, carrier, trackingCode, due, currentActor.Get(), clock.GetUtcNow(), command.CourierId));
        var days = command.ArriveUntil is { } day ? new ExpectedDays(day, day) : await dates.ForShipmentAsync(isOwn, ct);
        order.Expect(days.From, days.Until);
        return order.Id;
    }
}
