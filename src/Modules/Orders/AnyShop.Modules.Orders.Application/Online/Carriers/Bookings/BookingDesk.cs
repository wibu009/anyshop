using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.Online.ReportDelivery;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Online.Carriers.Bookings;

/// <summary>Writes down what a carrier said about a parcel, each time in one transaction and after locking the order.</summary>
internal sealed class BookingDesk(
    IOnlineOrderRepository online, IOrderRepository orders, OnlineDesk desk, DeliveryReporter reporter, DeliveryDates dates, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public Task AcceptAsync(Guid bookingId, CarrierAcceptance answer, CancellationToken ct) => ChangeAsync(bookingId, async (order, booking) =>
    {
        if (booking.IsOpen && booking.TrackingCode is null)
        {
            booking.Accept(answer.Code, answer.Fee, clock.GetUtcNow());
            await ExpectAsync(order, answer.ArriveOn, ct);
        }
    }, ct);

    public Task RefuseAsync(Guid bookingId, string why, CancellationToken ct) => ChangeAsync(bookingId, (order, booking) =>
    {
        if (booking.IsOpen && booking.TrackingCode is null)
        {
            // Nobody has to be told not to come.
            booking.Refuse(why, clock.GetUtcNow());
            order.Unbook();
        }

        return Task.CompletedTask;
    }, ct);

    public Task CancelAsync(Guid bookingId, CancellationToken ct) => ChangeAsync(bookingId, (order, booking) =>
    {
        if (booking.Status == CarrierBookingStatus.Cancelling)
        {
            booking.Cancel(problem: null, clock.GetUtcNow());
            order.Unbook();
        }

        return Task.CompletedTask;
    }, ct);

    /// <summary>The carrier does not cancel it any more, most likely because it has the goods.</summary>
    public Task GoOnAsync(Guid bookingId, string code, string why, CancellationToken ct) => ChangeAsync(bookingId, (_, booking) =>
    {
        if (booking.Status == CarrierBookingStatus.Cancelling)
        {
            if (booking.TrackingCode is null)
            {
                booking.Accept(code, fee: null, clock.GetUtcNow());
            }

            booking.GoOn(why);
        }

        return Task.CompletedTask;
    }, ct);

    public Task NoticeAsync(Guid bookingId, string problem, CancellationToken ct) => ChangeAsync(bookingId, (_, booking) =>
    {
        if (booking.ClosedAt is null)
        {
            booking.Notice(problem);
        }

        return Task.CompletedTask;
    }, ct);

    /// <summary>Nobody can ask the carrier any more, so people take over.</summary>
    public Task GiveUpAsync(Guid bookingId, string problem, CancellationToken ct) => ChangeAsync(bookingId, (order, booking) =>
    {
        if (booking.IsOpen)
        {
            booking.Cancel(problem, clock.GetUtcNow());
            order.Unbook();
        }
        else if (booking.ClosedAt is null)
        {
            booking.Notice(problem);
            booking.Close(clock.GetUtcNow());
        }

        return Task.CompletedTask;
    }, ct);

    /// <returns>True if there is nothing more to ask.</returns>
    public Task<Result<bool>> WriteAsync(Guid bookingId, CarrierLink link, CarrierNews news, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<bool>($"booking:{bookingId}", async () =>
        {
            if (await LoadAsync(bookingId, ct) is not var (order, booking) || booking.ClosedAt is not null)
            {
                return true;
            }

            var now = clock.GetUtcNow();
            if (news.Stage == CarrierStage.Cancelled && booking.ShipmentId is null)
            {
                booking.Cancel(booking.Status == CarrierBookingStatus.Cancelling ? null : news.Reason ?? "The carrier cancelled it.", now);
                order.Unbook();
                return true;
            }

            if (news.Stage == CarrierStage.Waiting)
            {
                if (booking.ShipmentId is null)
                {
                    await ExpectAsync(order, news.ArriveOn, ct);
                    // For example why the driver came in vain.
                    booking.Notice(news.Reason ?? (booking.Status == CarrierBookingStatus.Booked ? booking.Problem : null));
                }

                return false;
            }

            var actor = new Actor(ActorType.Integration, link.Id, OnBehalfOfId: null);
            var left = await LeaveAsync(order, booking, link, actor, news, ct);
            if (!left.IsSuccess)
            {
                return left.Error;
            }

            var shipment = left.Value;
            if (news.IsPaidOut)
            {
                booking.PayOut(now);
            }

            if (shipment.ClosedAt is null)
            {
                await ExpectAsync(order, news.ArriveOn, ct);
                if (booking.Stage != news.Stage)
                {
                    var moved = await MoveAsync(order, shipment, news, actor, ct);
                    if (!moved.IsSuccess)
                    {
                        return moved.Error;
                    }
                }
            }

            booking.Reach(news.Stage);
            var isOver = news.Stage is CarrierStage.CameBack or CarrierStage.Lost or CarrierStage.Cancelled || shipment.Status == ShipmentStatus.CameBack
                || (news.Stage == CarrierStage.Delivered && (booking.ToCollect == 0 || booking.PaidOutAt is not null));
            if (isOver)
            {
                booking.Close(now);
            }

            return isOver;
        }, ct);

    /// <summary>The carrier has the goods. The first news that says so takes them out of the stock.</summary>
    private async Task<Result<Shipment>> LeaveAsync(Order order, CarrierBooking booking, CarrierLink link, Actor actor, CarrierNews news, CancellationToken ct)
    {
        if (booking.ShipmentId is { } id)
        {
            return (await online.FindShipmentAsync(id, ct))!;
        }

        var handedOver = order.HandToCarrier(await desk.GetDueAsync(order, ct), asBooked: true);
        if (!handedOver.IsSuccess)
        {
            return handedOver.Error;
        }

        var taken = await desk.TakeOutAsync(order, ct, actor);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        var shipment = Shipment.Send(Guid.CreateVersion7(), order.Id, link.Name, booking.TrackingCode ?? news.Code, booking.ToCollect, actor, clock.GetUtcNow());
        online.Add(shipment);
        await unitOfWork.SaveChangesAsync(ct);
        booking.Leave(shipment.Id);
        if (order.ArriveUntil is null)
        {
            var days = await dates.ForShipmentAsync(isOwn: false, ct);
            order.Expect(days.From, days.Until);
        }

        return shipment;
    }

    private async Task<Result> MoveAsync(Order order, Shipment shipment, CarrierNews news, Actor actor, CancellationToken ct)
    {
        switch (news.Stage)
        {
            case CarrierStage.Moving:
                Step(DeliveryStepKind.Moving);
                return Result.Success;
            case CarrierStage.Delayed:
                Step(DeliveryStepKind.Delayed);
                return Result.Success;
            case CarrierStage.OutForDelivery:
                if (shipment.Status == ShipmentStatus.Failed)
                {
                    var again = await reporter.ReportAsync(order, shipment, DeliveryReport.TryAgain, "", collected: null, actor, ct);
                    if (!again.IsSuccess)
                    {
                        return again;
                    }
                }

                Step(DeliveryStepKind.OutForDelivery);
                return Result.Success;
            case CarrierStage.Delivered:
                return await reporter.ReportAsync(order, shipment, DeliveryReport.Delivered, "", news.Collects, actor, ct);
            case CarrierStage.NotDelivered or CarrierStage.ComingBack or CarrierStage.CameBack or CarrierStage.Lost or CarrierStage.Cancelled when shipment.Status == ShipmentStatus.OnTheWay:
                var why = news.Reason ?? news.Stage switch
                {
                    CarrierStage.Lost => "The carrier lost it or broke it.",
                    CarrierStage.NotDelivered => "The carrier could not deliver it.",
                    _ => "The carrier brings it back.",
                };
                return await reporter.ReportAsync(order, shipment, DeliveryReport.Failed, why.Length <= 200 ? why : why[..200], collected: null, actor, ct);
            default:
                return Result.Success;
        }

        void Step(DeliveryStepKind kind) => online.Add(DeliveryStep.Create(Guid.CreateVersion7(), order.Id, kind, place: null, note: null, actor, clock.GetUtcNow()));
    }

    /// <summary>A day that is over is no promise.</summary>
    private async Task ExpectAsync(Order order, DateOnly? day, CancellationToken ct)
    {
        if (day is { } until && until >= await dates.GetTodayAsync(ct))
        {
            order.Expect(until, until);
        }
    }

    private Task ChangeAsync(Guid bookingId, Func<Order, CarrierBooking, Task> change, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<bool>($"booking:{bookingId}", async () =>
        {
            if (await LoadAsync(bookingId, ct) is var (order, booking))
            {
                await change(order, booking);
            }

            return true;
        }, ct);

    private async Task<(Order Order, CarrierBooking Booking)?> LoadAsync(Guid bookingId, CancellationToken ct)
    {
        if (await online.FindBookingAsync(bookingId, ct) is not { } booking || await orders.LockAsync(booking.OrderId, ct) is not { } order)
        {
            return null;
        }

        // It may have changed while this waited for the order.
        await online.ReloadAsync(booking, ct);
        return (order, booking);
    }
}
