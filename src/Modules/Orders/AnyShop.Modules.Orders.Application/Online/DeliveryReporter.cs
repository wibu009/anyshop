using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Common.Domain;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online.ReportDelivery;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>Writes down what happened to a shipment, whoever says so: the shop, the person who delivers, or a carrier. The order must be locked.</summary>
internal sealed class DeliveryReporter(IOnlineOrderRepository online, IPayments payments, OrderDebt debt, Positions positions, DeliveryDates dates, IAuditLog audit, ISettings settings, IUnitOfWork unitOfWork, TimeProvider clock)
{
    /// <param name="stepId">So a message that arrives twice counts once.</param>
    public async Task<Result> ReportAsync(
        Order order, Shipment shipment, DeliveryReport report, string reason, decimal? collected, Actor actor, CancellationToken ct, Guid? stepId = null)
    {
        var now = clock.GetUtcNow();
        var reported = report switch
        {
            DeliveryReport.Failed => shipment.Fail(reason),
            DeliveryReport.TryAgain => shipment.TryAgain(),
            _ => shipment.Deliver(now),
        };
        if (!reported.IsSuccess)
        {
            return reported;
        }

        if (report == DeliveryReport.Delivered)
        {
            order.Arrive(now, (await BusinessCalendar.LoadAsync(settings, ct)).EndAfter);
            order.Tell(OrderNews.Delivered);
            if ((collected ?? shipment.ToCollect) is > 0 and var cash)
            {
                await payments.RecordCashOnDeliveryAsync(order.Id, cash, ct, actor);
            }

            await unitOfWork.SaveChangesAsync(ct);
            await debt.UpdateAsync(order, ct);
        }
        else
        {
            // The reason stays in the shop, because it is not written for the customer.
            online.Add(DeliveryStep.Create(stepId ?? Guid.CreateVersion7(), order.Id,
                report == DeliveryReport.Failed ? DeliveryStepKind.Failed : DeliveryStepKind.TryAgain, null, null, actor, now));
        }

        audit.Record(new AuditEvent($"delivery.{report.ToString().ToLowerInvariant()}", "Order", order.Id.ToString(), $"Reported the delivery of order {order.Number}: {report}") { Actor = actor });
        if (report == DeliveryReport.TryAgain && shipment.CourierId is not null && order.ArriveUntil < await dates.GetTodayAsync(ct))
        {
            // Our own people bring it on the day on which they try it.
            var days = await dates.ForShipmentAsync(isOwn: true, ct);
            order.Expect(days.From, days.Until);
        }

        if (report != DeliveryReport.TryAgain)
        {
            await positions.ClearAsync(shipment.Id, ct);
        }

        return Result.Success;
    }
}
