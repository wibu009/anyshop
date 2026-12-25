using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Outbox;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Orders.Application.Online.Carriers.Bookings;

/// <summary>
/// Accompanies a parcel from the first question to the last cent. The carrier is always asked outside a transaction, and what
/// it said is saved in one. A message of the carrier only wakes this work up, so it does not matter whether one gets lost,
/// arrives twice or is forged.
/// </summary>
internal sealed partial class CarrierBookingWorker(IReadDb db, CarrierAccounts accounts, BookingDesk desk, TimeProvider clock, ILogger<CarrierBookingWorker> logger) : IOutboxHandler
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan BetweenQuestions = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan BetweenQuestionsAboutMoney = TimeSpan.FromHours(6);

    /// <summary>After that, a person has to look for the parcel.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromDays(60);

    /// <summary>A request that is still on its way, or that the carrier is still working on, can make a parcel later. Longer than two requests may take.</summary>
    private static readonly TimeSpan UntilUnknownIsSure = TimeSpan.FromMinutes(3);

    public string Kind => CarrierWork.Booking;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (await db.Query<CarrierBooking>().SingleOrDefaultAsync(b => b.Id == subjectId, ct) is not { ClosedAt: null } booking)
        {
            return null;
        }

        var link = await db.Query<CarrierLink>().SingleAsync(c => c.Id == booking.CarrierId, ct);
        if (link.RemovedAt is not null)
        {
            await desk.GiveUpAsync(booking.Id, "The carrier was disconnected. Look in its portal what became of this parcel.", ct);
            return null;
        }

        if (accounts.Find(link.Provider) is not { } carrier || accounts.Open(link) is not { } account)
        {
            // Never give up here: with the right key, the shop can ask again.
            LogUnreadable(link.Id);
            await desk.FailAsync(booking.Id, "The server cannot read the key of this carrier any more. The owner has to enter it again on the page \"Carriers\".", isSure: true, ct);
            return TimeSpan.FromMinutes(30);
        }

        if (clock.GetUtcNow() > booking.CreatedAt + Patience)
        {
            await desk.GiveUpAsync(booking.Id, "The carrier has had no news for a long time. Look in its portal what became of this parcel.", ct);
            return null;
        }

        return booking.Status switch
        {
            CarrierBookingStatus.Waiting => await BookAsync(booking, link, carrier, account, ct),
            CarrierBookingStatus.Cancelling => await StopAsync(booking, link, carrier, account, ct),
            _ => await AskAsync(booking, link, carrier, account, ct),
        };
    }

    private async Task<TimeSpan?> BookAsync(CarrierBooking booking, CarrierLink link, ICarrier carrier, CarrierAccount account, CancellationToken ct)
    {
        if (!await desk.TryAsync(booking.Id, ct))
        {
            return Soon;
        }

        var order = await db.Query<Order>().Include(o => o.Lines).SingleAsync(o => o.Id == booking.OrderId, ct);
        var contact = await db.Query<OrderContact>().SingleAsync(c => c.OrderId == booking.OrderId, ct);
        var parcel = new Parcel(booking.Reference, new Receiver(contact.Name, contact.Phone, contact.Street ?? "", contact.Ward ?? "", contact.Province ?? ""),
            new ParcelBox(booking.Weight, booking.Length, booking.Width, booking.Height), booking.ToCollect, order.Total - order.DeliveryFee, booking.MayOpen, booking.Note,
            [.. order.Lines.OrderBy(l => l.Position).GroupBy(l => (l.VariantId, l.UnitPrice)).Select(g => new ParcelItem(g.First().ProductName, g.First().Sku, g.Sum(l => l.Quantity), g.Key.UnitPrice))]);
        var answer = await carrier.BookAsync(account, parcel, ct);
        if (answer is { Refusal: not null, IsLockedOut: false } && booking.TriedAt is not null)
        {
            // An earlier try may have worked, and this one is refused only because of that, or for another reason.
            var earlier = await carrier.AskAsync(account, null, booking.Reference, ct);
            answer = earlier.Value is { } first ? new CarrierAcceptance(first.Code, first.Fee, first.ArriveOn) : earlier.IsUnknown ? answer : earlier.As<CarrierAcceptance>();
            if (earlier is { Refusal: not null, IsUnknown: false, IsLockedOut: false })
            {
                return await FailAsync(booking, link, earlier, ct);
            }
        }

        if (answer is { Refusal: { } why, IsLockedOut: false })
        {
            await desk.RefuseAsync(booking.Id, why, ct);
            return null;
        }

        if (answer.Value is null)
        {
            return await FailAsync(booking, link, answer, ct);
        }

        if (!await desk.AcceptAsync(booking.Id, answer.Value, ct) && (await carrier.CancelAsync(account, answer.Value.Code, ct)).Value is null)
        {
            await desk.WarnOfStrayAsync(booking.Id, answer.Value.Code, ct);
        }

        // Somebody may have stopped it while the carrier was thinking.
        return Soon;
    }

    private async Task<TimeSpan?> StopAsync(CarrierBooking booking, CarrierLink link, ICarrier carrier, CarrierAccount account, CancellationToken ct)
    {
        var code = booking.TrackingCode;
        if (code is null && booking.TriedAt is null)
        {
            // Nobody has asked the carrier yet.
            await desk.CancelAsync(booking.Id, ct);
            return null;
        }

        if (code is null)
        {
            // The carrier may have got the request, and only its answer was lost.
            var found = await carrier.AskAsync(account, null, booking.Reference, ct);
            if (found.IsUnknown)
            {
                if (clock.GetUtcNow() < booking.TriedAt + UntilUnknownIsSure)
                {
                    return TimeSpan.FromSeconds(30);
                }

                await desk.CancelAsync(booking.Id, ct);
                return null;
            }

            if (found.Value is null)
            {
                return await FailAsync(booking, link, found, ct);
            }

            code = found.Value.Code;
        }

        var answer = await carrier.CancelAsync(account, code, ct);
        if (answer.Value is not null)
        {
            await desk.CancelAsync(booking.Id, ct);
            return null;
        }

        if (answer.Refusal is null || answer.IsLockedOut)
        {
            return await FailAsync(booking, link, answer, ct);
        }

        await desk.GoOnAsync(booking.Id, code, answer.Refusal, ct);
        return Soon;
    }

    private async Task<TimeSpan?> AskAsync(CarrierBooking booking, CarrierLink link, ICarrier carrier, CarrierAccount account, CancellationToken ct)
    {
        var askedAt = clock.GetUtcNow();
        var answer = await carrier.AskAsync(account, booking.TrackingCode, booking.Reference, ct);
        if (answer.Value is not { } news)
        {
            await FailAsync(booking, link, answer, ct);
            return BetweenQuestions;
        }

        if (link.Problem is not null)
        {
            await desk.NoticeLinkAsync(link.Id, null, ct);
        }

        var written = await desk.WriteAsync(booking.Id, link, news, askedAt, ct);
        if (!written.IsSuccess)
        {
            await desk.AlarmAsync(booking.Id, written.Error.Message, ct);
            return BetweenQuestions;
        }

        return written.Value ? null : news.Stage == CarrierStage.Delivered ? BetweenQuestionsAboutMoney : BetweenQuestions;
    }

    /// <summary>Nothing is known. The shop hears about it if it goes on, and the next question comes later each time.</summary>
    private async Task<TimeSpan?> FailAsync<T>(CarrierBooking booking, CarrierLink link, CarrierAnswer<T> answer, CancellationToken ct)
        where T : class
    {
        if (answer.IsLockedOut)
        {
            await desk.NoticeLinkAsync(link.Id, answer.Refusal, ct);
        }

        var problem = answer.IsLockedOut ? $"{link.Name} does not accept the key of the shop: {answer.Refusal}" : answer.Refusal ?? $"{link.Name} does not answer at the moment. AnyShop keeps asking.";
        LogNoAnswer(link.Name, booking.Id, answer.Refusal ?? "no answer");
        var failures = await desk.FailAsync(booking.Id, problem, isSure: answer.Refusal is not null, ct);
        return TimeSpan.FromSeconds(Math.Min(600, 5 * Math.Pow(2, Math.Min(failures, 10))));
    }

    [LoggerMessage(LogLevel.Warning, "{Carrier} gave no usable answer about the pick-up {BookingId}: {Reason}")]
    private partial void LogNoAnswer(string carrier, Guid bookingId, string reason);

    [LoggerMessage(LogLevel.Error, "The key of the carrier {CarrierId} cannot be opened. Check Secrets:Key")]
    private partial void LogUnreadable(Guid carrierId);
}
