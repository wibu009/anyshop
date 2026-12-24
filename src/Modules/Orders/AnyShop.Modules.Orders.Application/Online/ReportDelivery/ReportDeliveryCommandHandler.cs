using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.ReportDelivery;

internal sealed class ReportDeliveryCommandHandler(OnlineDesk desk, IPayments payments, OrderDebt debt, IAuditLog audit, Currency currency, ISettings settings, TimeProvider clock) : ICommandHandler<ReportDeliveryCommand, Guid>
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
        if (command.Report == DeliveryReport.Delivered && shipment.Status == ShipmentStatus.Delivered)
        {
            return order.Id;
        }

        var reported = command.Report switch
        {
            DeliveryReport.Failed => shipment.Fail(reason),
            DeliveryReport.TryAgain => shipment.TryAgain(),
            _ => shipment.Deliver(clock.GetUtcNow()),
        };
        if (!reported.IsSuccess)
        {
            return reported.Error;
        }

        if (command.Report == DeliveryReport.Delivered)
        {
            order.Arrive(clock.GetUtcNow(), (await BusinessCalendar.LoadAsync(settings, ct)).EndAfter);
            if ((command.Collected ?? shipment.ToCollect) is > 0 and var collected)
            {
                await payments.RecordCashOnDeliveryAsync(order.Id, collected, ct);
            }

            await debt.UpdateAsync(order, ct);
        }

        audit.Record(new AuditEvent($"delivery.{command.Report.ToString()!.ToLowerInvariant()}", "Order", order.Id.ToString(),
            $"Reported the delivery of order {order.Number}: {command.Report}"));
        return order.Id;
    }
}
