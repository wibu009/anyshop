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

    /// <summary>So many tries without an answer are worth a word to the shop.</summary>
    private const int TriesBeforeWarning = 3;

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
            return TimeSpan.FromMinutes(30);
        }

        if (clock.GetUtcNow() > booking.CreatedAt + Patience)
        {
            await desk.GiveUpAsync(booking.Id, "The carrier has had no news for a long time. Look in its portal what became of this parcel.", ct);
            return null;
        }

        return booking.Status switch
        {
            CarrierBookingStatus.Waiting => await BookAsync(booking, link, carrier, account, attempt, ct),
            CarrierBookingStatus.Cancelling => await StopAsync(booking, link, carrier, account, attempt, ct),
            _ => await AskAsync(booking, link, carrier, account, ct),
        };
    }

    private async Task<TimeSpan?> BookAsync(CarrierBooking booking, CarrierLink link, ICarrier carrier, CarrierAccount account, int attempt, CancellationToken ct)
    {
        var order = await db.Query<Order>().Include(o => o.Lines).SingleAsync(o => o.Id == booking.OrderId, ct);
        var contact = await db.Query<OrderContact>().SingleAsync(c => c.OrderId == booking.OrderId, ct);
        var parcel = new Parcel(booking.Reference, new Receiver(contact.Name, contact.Phone, contact.Street ?? "", contact.Ward ?? "", contact.Province ?? ""),
            new ParcelBox(booking.Weight, booking.Length, booking.Width, booking.Height), booking.ToCollect, order.Total - order.DeliveryFee, booking.MayOpen, booking.Note,
            [.. order.Lines.OrderBy(l => l.Position).GroupBy(l => (l.VariantId, l.UnitPrice)).Select(g => new ParcelItem(g.First().ProductName, g.First().Sku, g.Sum(l => l.Quantity), g.Key.UnitPrice))]);
        var answer = await carrier.BookAsync(account, parcel, ct);
        if (answer.Refusal is { } why)
        {
            await desk.RefuseAsync(booking.Id, why, ct);
            return null;
        }

        if (answer.Value is null)
        {
            return await WarnAsync(booking, link, attempt, ct);
        }

        await desk.AcceptAsync(booking.Id, answer.Value, ct);
        // Somebody may have stopped it while the carrier was thinking.
        return Soon;
    }

    private async Task<TimeSpan?> StopAsync(CarrierBooking booking, CarrierLink link, ICarrier carrier, CarrierAccount account, int attempt, CancellationToken ct)
    {
        var code = booking.TrackingCode;
        if (code is null)
        {
            // The carrier may have got the request, and only its answer was lost.
            var found = await carrier.AskAsync(account, null, booking.Reference, ct);
            if (found.Refusal is not null)
            {
                await desk.CancelAsync(booking.Id, ct);
                return null;
            }

            code = found.Value?.Code;
        }

        var answer = code is null ? CarrierAnswer<CarrierDone>.None : await carrier.CancelAsync(account, code, ct);
        if (answer.Value is not null)
        {
            await desk.CancelAsync(booking.Id, ct);
            return null;
        }

        if (answer.Refusal is null)
        {
            return await WarnAsync(booking, link, attempt, ct);
        }

        await desk.GoOnAsync(booking.Id, code!, answer.Refusal, ct);
        return Soon;
    }

    private async Task<TimeSpan?> AskAsync(CarrierBooking booking, CarrierLink link, ICarrier carrier, CarrierAccount account, CancellationToken ct)
    {
        var answer = await carrier.AskAsync(account, booking.TrackingCode, booking.Reference, ct);
        if (answer.Value is not { } news)
        {
            return BetweenQuestions;
        }

        var written = await desk.WriteAsync(booking.Id, link, news, ct);
        if (!written.IsSuccess)
        {
            await desk.NoticeAsync(booking.Id, written.Error.Message, ct);
            return BetweenQuestions;
        }

        return written.Value ? null : news.Stage == CarrierStage.Delivered ? BetweenQuestionsAboutMoney : BetweenQuestions;
    }

    private async Task<TimeSpan?> WarnAsync(CarrierBooking booking, CarrierLink link, int attempt, CancellationToken ct)
    {
        if (attempt >= TriesBeforeWarning)
        {
            await desk.NoticeAsync(booking.Id, $"{link.Name} does not answer at the moment. AnyShop keeps asking.", ct);
        }

        return TimeSpan.FromSeconds(Math.Min(600, 5 * Math.Pow(2, Math.Min(attempt, 10))));
    }

    [LoggerMessage(LogLevel.Error, "The key of the carrier {CarrierId} cannot be opened. Check Secrets:Key")]
    private partial void LogUnreadable(Guid carrierId);
}
