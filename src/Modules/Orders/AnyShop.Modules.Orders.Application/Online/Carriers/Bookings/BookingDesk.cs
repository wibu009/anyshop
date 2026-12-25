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
    /// <summary>So many questions without an answer are worth a word to the shop.</summary>
    private const int FailuresBeforeWarning = 3;

    /// <summary>Writes down that the carrier is asked to come now. After that, only the carrier knows whether it has the parcel.</summary>
    /// <returns>False if somebody stopped it. Then nobody asks.</returns>
    public async Task<bool> TryAsync(Guid bookingId, CancellationToken ct)
    {
        var isWanted = false;
        await ChangeAsync(bookingId, (_, booking) =>
        {
            if (booking.Status == CarrierBookingStatus.Waiting)
            {
                booking.Try(clock.GetUtcNow());
                isWanted = true;
            }

            return Task.CompletedTask;
        }, ct);
        return isWanted;
    }

    /// <returns>False if nobody wants the parcel any more, so somebody has to tell the carrier.</returns>
    public async Task<bool> AcceptAsync(Guid bookingId, CarrierAcceptance answer, CancellationToken ct)
    {
        var isWanted = true;
        await ChangeAsync(bookingId, async (order, booking) =>
        {
            if (booking.IsOpen && booking.TrackingCode is null)
            {
                booking.Accept(answer.Code, answer.Fee, clock.GetUtcNow());
                booking.Expect(answer.ArriveOn);
                await ExpectAsync(order, answer.ArriveOn, ct);
            }

            isWanted = booking.ClosedAt is null;
        }, ct);
        return isWanted;
    }

    /// <summary>The carrier has a parcel that the shop gave up, and does not cancel it.</summary>
    public Task WarnOfStrayAsync(Guid bookingId, string code, CancellationToken ct) =>
        ChangeAsync(bookingId, (_, booking) => Done(() => booking.Alarm($"The carrier made the parcel {code} after the pick-up was cancelled. Cancel it in the portal of the carrier.")), ct);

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

    /// <param name="problem">Only shown after some failures in a row, because one means nothing.</param>
    /// <returns>How many questions in a row had no usable answer.</returns>
    public async Task<int> FailAsync(Guid bookingId, string problem, bool isSure, CancellationToken ct)
    {
        var failures = 0;
        await ChangeAsync(bookingId, (_, booking) => Done(() =>
        {
            if (booking.ClosedAt is null)
            {
                booking.Fail();
                if (!booking.NeedsLook && (isSure || booking.Failures >= FailuresBeforeWarning))
                {
                    booking.Notice(problem);
                }

                failures = booking.Failures;
            }
        }), ct);
        return failures;
    }

    /// <summary>Something that people have to decide.</summary>
    public Task AlarmAsync(Guid bookingId, string problem, CancellationToken ct) => ChangeAsync(bookingId, (_, booking) => Done(() =>
    {
        if (booking.ClosedAt is null)
        {
            booking.Alarm(problem);
        }
    }), ct);

    /// <summary>What is wrong with the whole connection is shown where the owner can repair it.</summary>
    public async Task NoticeLinkAsync(Guid carrierId, string? problem, CancellationToken ct) =>
        await unitOfWork.InTransactionAsync<bool>("carriers", async () =>
        {
            (await online.FindCarrierAsync(carrierId, ct))?.Notice(problem);
            return true;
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
            booking.Alarm(problem);
            booking.Close(clock.GetUtcNow());
        }

        return Task.CompletedTask;
    }, ct);

    /// <returns>True if there is nothing more to ask.</returns>
    public Task<Result<bool>> WriteAsync(Guid bookingId, CarrierLink link, CarrierNews news, DateTimeOffset askedAt, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<bool>($"booking:{bookingId}", async () =>
        {
            if (await LoadAsync(bookingId, ct) is not var (order, booking) || booking.ClosedAt is not null)
            {
                return true;
            }

            if (!booking.IsNews(askedAt))
            {
                // Another question was asked later and answered first.
                return false;
            }

            var now = clock.GetUtcNow();
            booking.Hear();
            booking.LearnFee(news.Fee);
            if (news.Stage is CarrierStage.Cancelled or CarrierStage.NotPickedUp && booking.ShipmentId is null)
            {
                booking.Cancel(booking.Status == CarrierBookingStatus.Cancelling ? null
                    : news.Reason ?? (news.Stage == CarrierStage.Cancelled ? "The carrier cancelled it." : "The carrier could not pick it up, and does not try again."), now);
                order.Unbook();
                return true;
            }

            if (news.Stage == CarrierStage.Waiting)
            {
                if (booking.ShipmentId is null)
                {
                    if (booking.Expect(news.ArriveOn))
                    {
                        await ExpectAsync(order, news.ArriveOn, ct);
                    }

                    if (!booking.NeedsLook)
                    {
                        // For example why the driver came in vain.
                        booking.Notice(news.Reason);
                    }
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

            var isClosed = shipment.ClosedAt is not null;
            if (!isClosed)
            {
                if (booking.Expect(news.ArriveOn))
                {
                    await ExpectAsync(order, news.ArriveOn, ct);
                }

                if (booking.Stage != news.Stage)
                {
                    var moved = await MoveAsync(order, shipment, news, actor, ct);
                    if (!moved.IsSuccess)
                    {
                        return moved.Error;
                    }
                }
            }

            if (isClosed && booking.Stage != news.Stage && Contradicts(shipment, news.Stage))
            {
                booking.Alarm(shipment.Status == ShipmentStatus.Delivered
                    ? "Somebody in the shop said that this parcel arrived, but the carrier says that the customer does not have it. Look for the goods and the money."
                    : "Somebody in the shop said that this parcel came back, but the carrier says that the customer has it. Look for the goods and the money.");
            }
            else if (!isClosed && news is { Stage: CarrierStage.Delivered, Collects: { } cash } && cash != booking.ToCollect)
            {
                booking.Alarm($"The carrier collected {DecimalText.Format(cash)} and not {DecimalText.Format(booking.ToCollect)}. Maybe the customer took only a part of the goods.");
            }

            booking.Reach(news.Stage);
            var isOver = news.Stage is CarrierStage.CameBack or CarrierStage.Lost or CarrierStage.Cancelled || shipment.Status == ShipmentStatus.CameBack
                || (news.Stage == CarrierStage.Delivered && ((news.Collects ?? booking.ToCollect) == 0 || booking.PaidOutAt is not null));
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

        var taken = await desk.TakeOutAsync(order, ct, actor, booking.CreatedAt);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        var shipment = Shipment.Send(Guid.CreateVersion7(), order.Id, link.Name, booking.TrackingCode ?? news.Code, booking.ToCollect, actor, clock.GetUtcNow());
        online.Add(shipment);
        await unitOfWork.SaveChangesAsync(ct);
        booking.Leave(shipment.Id);
        if (booking.ArriveOn is null && news.ArriveOn is null)
        {
            // The carrier says no day, so the days on the way begin now (rule 5.14).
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

    private static bool Contradicts(Shipment shipment, CarrierStage stage) =>
        shipment.Status == ShipmentStatus.Delivered ? stage is CarrierStage.NotDelivered or CarrierStage.ComingBack or CarrierStage.CameBack or CarrierStage.Lost or CarrierStage.Cancelled
            : stage == CarrierStage.Delivered;

    /// <summary>A day that is over is no promise.</summary>
    private async Task ExpectAsync(Order order, DateOnly? day, CancellationToken ct)
    {
        if (day is { } until && until >= await dates.GetTodayAsync(ct))
        {
            order.Expect(until, until);
        }
    }

    private static Task Done(Action change)
    {
        change();
        return Task.CompletedTask;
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
