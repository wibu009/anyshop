using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Domain.Online;

public enum CarrierBookingStatus
{
    /// <summary>The carrier was not asked yet, or did not answer yet.</summary>
    Waiting,

    /// <summary>The carrier comes for the goods. They are still in the shop.</summary>
    Booked,

    /// <summary>Somebody wants to stop it, and the carrier has not agreed yet.</summary>
    Cancelling,

    /// <summary>The carrier has the goods. From now on, the shipment says what happens.</summary>
    Gone,
    Cancelled,

    /// <summary>The carrier does not take it, for example because of the address.</summary>
    Refused,
}

/// <summary>Where the goods are, in the words that all carriers have in common.</summary>
public enum CarrierStage
{
    /// <summary>The carrier comes for them.</summary>
    Waiting,
    PickedUp,

    /// <summary>Between the places of the carrier.</summary>
    Moving,

    /// <summary>The driver came in vain, and the carrier does not try again.</summary>
    NotPickedUp,
    OutForDelivery,
    Delayed,
    Delivered,

    /// <summary>Nobody took them. The carrier may try again.</summary>
    NotDelivered,
    ComingBack,

    /// <summary>The carrier says that the shop has them again. Somebody has to look at them.</summary>
    CameBack,

    /// <summary>Lost, broken or thrown away.</summary>
    Lost,
    Cancelled,
}

/// <summary>
/// What the shop agreed with a carrier that it is connected to: come for this parcel and collect this much money. The goods
/// only leave the stock when the carrier says that it has them (rule 5.3).
/// </summary>
public sealed class CarrierBooking
{
    public const int MostLetters = 300;

    private CarrierBooking()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid CarrierId { get; private set; }

    /// <summary>How the carrier recognizes the same request, so asking twice never makes two parcels.</summary>
    public string Reference { get; private set; } = null!;
    public CarrierBookingStatus Status { get; private set; }
    public CarrierStage Stage { get; private set; }
    public string? TrackingCode { get; private set; }

    /// <summary>What the carrier was told to collect. Money that arrives another way later does not change it (rule 6.8).</summary>
    public decimal ToCollect { get; private set; }

    /// <summary>What the carrier charges the shop, as it said when it accepted the parcel.</summary>
    public decimal? Fee { get; private set; }

    /// <summary>In grams.</summary>
    public int Weight { get; private set; }

    /// <summary>In centimeters.</summary>
    public int Length { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }

    /// <summary>The customer may look at the goods before paying.</summary>
    public bool MayOpen { get; private set; }
    public string? Note { get; private set; }

    /// <summary>What went wrong, or the words of the carrier.</summary>
    public string? Problem { get; private set; }

    /// <summary>The problem does not solve itself. The order stays in the list of work until somebody has looked at it.</summary>
    public bool NeedsLook { get; private set; }

    /// <summary>When the carrier was asked to come for the last time, whatever it answered.</summary>
    public DateTimeOffset? TriedAt { get; private set; }

    /// <summary>When the carrier was asked for what the shop knows now.</summary>
    public DateTimeOffset? NewsFrom { get; private set; }

    /// <summary>So many questions in a row had no usable answer.</summary>
    public int Failures { get; private set; }

    /// <summary>The day of arrival in the last news. The same day again does not replace what somebody in the shop promised since.</summary>
    public DateOnly? ArriveOn { get; private set; }
    public Guid? ShipmentId { get; private set; }

    /// <summary>The carrier says that it paid out the money it collected.</summary>
    public DateTimeOffset? PaidOutAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? BookedAt { get; private set; }

    /// <summary>From then on, there is nothing more to ask the carrier.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    /// <summary>The goods are in the shop, and a carrier comes for them or will soon.</summary>
    public bool IsOpen => Status is CarrierBookingStatus.Waiting or CarrierBookingStatus.Booked or CarrierBookingStatus.Cancelling;

    public static CarrierBooking Create(Guid id, Order order, Guid carrierId, decimal toCollect, ParcelBox box, bool mayOpen, string? note, Actor actor, DateTimeOffset now) =>
        new()
        {
            // The number is for people. The rest keeps it unique, also if somebody connects a new shop to the same account.
            Id = id, OrderId = order.Id, CarrierId = carrierId, Reference = $"{order.Number}-{id.ToString("N")[^8..]}", ToCollect = toCollect,
            Weight = box.Weight, Length = box.Length, Width = box.Width, Height = box.Height, MayOpen = mayOpen, Note = note, Actor = actor, CreatedAt = now,
        };

    /// <summary>The carrier accepted it. Somebody may have wanted to stop it in the meantime, and that still counts.</summary>
    public void Accept(string trackingCode, decimal? fee, DateTimeOffset now)
    {
        (TrackingCode, Fee, BookedAt, Problem, Failures) = (trackingCode, fee, now, null, 0);
        if (Status == CarrierBookingStatus.Waiting)
        {
            Status = CarrierBookingStatus.Booked;
        }
    }

    /// <summary>Right before the carrier is asked to come. From now on, it may have a parcel, whatever happens to the answer.</summary>
    public void Try(DateTimeOffset now) => TriedAt = now;

    public void Refuse(string problem, DateTimeOffset now) => (Status, Problem, ClosedAt) = (CarrierBookingStatus.Refused, Cut(problem), now);

    /// <summary>Asks the carrier to stop. It is only cancelled when the carrier says so.</summary>
    public void Stop() => (Status, Problem) = (CarrierBookingStatus.Cancelling, null);

    /// <summary>The carrier does not stop any more.</summary>
    public void GoOn(string problem) => (Status, Problem, NeedsLook) = (CarrierBookingStatus.Booked, Cut(problem), true);

    public void Cancel(string? problem, DateTimeOffset now) => (Status, Problem, NeedsLook, ClosedAt) = (CarrierBookingStatus.Cancelled, Cut(problem), false, now);

    /// <summary>The carrier has the goods.</summary>
    public void Leave(Guid shipmentId) => (Status, ShipmentId, Problem, NeedsLook) = (CarrierBookingStatus.Gone, shipmentId, null, false);

    public void Reach(CarrierStage stage) => Stage = stage;

    /// <summary>Two questions can be on their way at the same time, and the answer to the older one can arrive last.</summary>
    /// <param name="askedAt">When the carrier was asked.</param>
    /// <returns>False if the shop knows something newer already.</returns>
    public bool IsNews(DateTimeOffset askedAt)
    {
        if (askedAt < NewsFrom)
        {
            return false;
        }

        NewsFrom = askedAt;
        return true;
    }

    public void Notice(string? problem) => Problem = Cut(problem);

    /// <summary>Somebody has to do something.</summary>
    public void Alarm(string problem) => (Problem, NeedsLook) = (Cut(problem), true);

    /// <summary>Somebody has looked at it.</summary>
    public void Calm() => (Problem, NeedsLook) = (null, false);

    /// <summary>The carrier gave no usable answer.</summary>
    public void Fail() => Failures++;

    /// <summary>The carrier answers. What was only about its silence is over.</summary>
    public void Hear()
    {
        if (Failures > 0 && !NeedsLook)
        {
            Problem = null;
        }

        Failures = 0;
    }

    /// <returns>Whether this is another day than in the news before.</returns>
    public bool Expect(DateOnly? day)
    {
        var isNew = day is not null && day != ArriveOn;
        ArriveOn = day ?? ArriveOn;
        return isNew;
    }

    /// <summary>If the answer to the booking got lost, the fee comes later.</summary>
    public void LearnFee(decimal? fee) => Fee ??= fee;

    public void PayOut(DateTimeOffset now) => PaidOutAt ??= now;

    public void Close(DateTimeOffset now) => ClosedAt ??= now;

    /// <summary>Its texts may lead to the customer (rule 10.2).</summary>
    public void Forget() => (TrackingCode, Note, Problem) = (null, null, null);

    /// <summary>The words of a carrier can be longer than a sentence.</summary>
    private static string? Cut(string? text) => text is { Length: > MostLetters } ? $"{text[..(MostLetters - 1)]}…" : text;
}

/// <param name="Weight">In grams.</param>
/// <param name="Length">In centimeters, like the others.</param>
public sealed record ParcelBox(int Weight, int Length, int Width, int Height);
