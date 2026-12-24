using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.ReportDelivery;

internal sealed class ReportDeliveryCommandHandler(OnlineDesk desk, DeliveryReporter reporter, ICurrentAccess access, IAuditLog audit, Currency currency) : ICommandHandler<ReportDeliveryCommand, Guid>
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

        var locked = await desk.LockShipmentAsync(command.ShipmentId, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var (order, shipment) = locked.Value;
        if (!access.Get().Has(Permission.ManageOnlineOrders) && shipment.CourierId != access.Get().Actor.Id)
        {
            return OnlineOrderErrors.ShipmentNotFound;
        }

        if (command.Report == DeliveryReport.Delivered && shipment.Status == ShipmentStatus.Delivered)
        {
            return order.Id;
        }

        var reported = await reporter.ReportAsync(order, shipment, command.Report!.Value, reason, command.Collected, access.Get().Actor, ct);
        if (!reported.IsSuccess)
        {
            return reported.Error;
        }

        audit.Record(new AuditEvent($"delivery.{command.Report.ToString()!.ToLowerInvariant()}", "Order", order.Id.ToString(),
            $"Reported the delivery of order {order.Number}: {command.Report}"));
        return order.Id;
    }
}
