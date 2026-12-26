using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.ReportDelivery;

internal sealed class ReportDeliveryCommandHandler(OnlineDesk desk, DeliveryReporter reporter, IColleagues colleagues, ICurrentAccess access, Currency currency) : ICommandHandler<ReportDeliveryCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ReportDeliveryCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(command.Report is not null, "report", "Say what happened.");
        var reason = command.Report == DeliveryReport.Failed ? checks.Text(command.Reason, "reason", "The reason", 200) : "";
        if (command.Collected is not null)
        {
            currency.CheckUnitAmount(checks, command.Collected, "collected", "The amount");
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        var locked = await desk.LockShipmentAsync(command.ShipmentId, ct, alsoCourier: true);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var (order, shipment) = locked.Value;
        if (await desk.IsFollowedAsync(order.Id, ct))
        {
            return OnlineOrderErrors.OfMarketplace;
        }

        if (!access.Get().Has(Permission.ManageOnlineOrders) && shipment.CourierId != access.Get().Actor.Id)
        {
            return OnlineOrderErrors.ShipmentNotFound;
        }

        if (command.Report == DeliveryReport.TryAgain && shipment.CourierId is { } before)
        {
            var courierId = command.CourierId ?? before;
            // Somebody who has the goods may go on. Everybody else has to be able to do it now.
            if (courierId != access.Get().Actor.Id && (await colleagues.GetCouriersAsync(order.LocationId, ct)).All(c => c.Id != courierId))
            {
                return Error.InvalidField("courierId", "This person may not deliver orders of this location. Choose somebody else.");
            }

            if (courierId != before && !access.Get().Has(Permission.ManageOnlineOrders))
            {
                return AccessErrors.NotAllowed;
            }

            shipment.GiveTo(courierId);
        }

        if (command.Report == DeliveryReport.Delivered && shipment.Status == ShipmentStatus.Delivered)
        {
            return order.Id;
        }

        var reported = await reporter.ReportAsync(order, shipment, command.Report!.Value, reason, command.Collected, access.Get().Actor, ct);
        return reported.IsSuccess ? order.Id : reported.Error;
    }
}
