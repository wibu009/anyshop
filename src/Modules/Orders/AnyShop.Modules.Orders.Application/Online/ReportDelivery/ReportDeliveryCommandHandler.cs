using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.ReportDelivery;

internal sealed class ReportDeliveryCommandHandler(OnlineDesk desk, IPayments payments, TimeProvider clock) : ICommandHandler<ReportDeliveryCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ReportDeliveryCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(command.Report is not null, "report", "Say what happened.");
        var reason = command.Report == DeliveryReport.Failed ? checks.Text(command.Reason, "reason", "The reason", 200) : "";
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
            order.Arrive(clock.GetUtcNow());
            var due = await desk.GetDueAsync(order, ct);
            var balance = due > 0 ? await payments.RecordCashOnDeliveryAsync(order.Id, due, ct) : await payments.GetBalanceAsync(order.Id, ct);
            order.UpdatePaymentStatus(balance.Paid, balance.Refunded);
        }

        return order.Id;
    }
}
