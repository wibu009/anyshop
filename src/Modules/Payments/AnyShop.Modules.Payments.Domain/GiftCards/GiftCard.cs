using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Domain.GiftCards;

/// <summary>
/// Money that somebody paid before choosing goods (rule 6.10). The shop owes it until it is spent, so selling a card is no
/// sale. Whoever has the code can spend it, like cash. The shop keeps only a hash of the code.
/// </summary>
public sealed class GiftCard
{
    private GiftCard()
    {
    }

    /// <summary>Chosen by the client.</summary>
    public Guid Id { get; private set; }
    public string CodeHash { get; private set; } = null!;

    /// <summary>The end of the code, so people can tell cards apart.</summary>
    public string LastFour { get; private set; } = null!;
    public Guid LocationId { get; private set; }
    public string Fingerprint { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static GiftCard Create(Guid id, GiftCardCode code, Guid locationId, string fingerprint, Actor actor, DateTimeOffset now) =>
        new() { Id = id, CodeHash = code.Hash, LastFour = code.LastFour, LocationId = locationId, Fingerprint = fingerprint, Actor = actor, CreatedAt = now };

    /// <summary>For a card that is lost. The old code does nothing any more, and the money stays.</summary>
    public void Replace(GiftCardCode code) => (CodeHash, LastFour) = (code.Hash, code.LastFour);
}

public enum GiftCardMoveKind
{
    /// <summary>A customer paid for the card.</summary>
    Sold,

    /// <summary>It paid for an order. The payment of the order has the same ID.</summary>
    Spent,

    /// <summary>Goods came back that it had paid for. The refund of the order has the same ID.</summary>
    GivenBack,

    /// <summary>The customer got the money, for example because the card was a mistake.</summary>
    PaidOut,
}

/// <summary>Everything that changed the money on a card. Rows are only ever added.</summary>
public sealed class GiftCardMove
{
    private GiftCardMove()
    {
    }

    public Guid Id { get; private set; }
    public Guid GiftCardId { get; private set; }
    public GiftCardMoveKind Kind { get; private set; }

    /// <summary>What the card has more afterwards. Negative if it has less.</summary>
    public decimal Amount { get; private set; }
    public Guid? OrderId { get; private set; }

    /// <summary>The part that is in the drawer, or left it. The rest went over the bank account. The entry in the drawer has the same ID.</summary>
    public decimal Cash { get; private set; }

    /// <summary>The drawer, or for a transfer the shift in which it came.</summary>
    public Guid? CashShiftId { get; private set; }

    /// <summary>What the bank wrote next to the transfer.</summary>
    public string? Reference { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static GiftCardMove Sold(GiftCard card, decimal amount, decimal cash, Guid? cashShiftId, string? reference) =>
        new() { Id = card.Id, GiftCardId = card.Id, Kind = GiftCardMoveKind.Sold, Amount = amount, Cash = cash, CashShiftId = cashShiftId, Reference = reference, Actor = card.Actor, CreatedAt = card.CreatedAt };

    public static GiftCardMove Spent(Payment payment, Guid cardId) =>
        new() { Id = payment.Id, GiftCardId = cardId, Kind = GiftCardMoveKind.Spent, Amount = -payment.Amount, OrderId = payment.OrderId, Actor = payment.Actor, CreatedAt = payment.CreatedAt };

    public static GiftCardMove GivenBack(Refund refund, Guid cardId) =>
        new() { Id = refund.Id, GiftCardId = cardId, Kind = GiftCardMoveKind.GivenBack, Amount = refund.Amount, OrderId = refund.OrderId, Actor = refund.Actor, CreatedAt = refund.CreatedAt };

    public static GiftCardMove PaidOut(Guid id, Guid cardId, decimal amount, Guid cashShiftId, Actor actor, DateTimeOffset now) =>
        new() { Id = id, GiftCardId = cardId, Kind = GiftCardMoveKind.PaidOut, Amount = -amount, Cash = -amount, CashShiftId = cashShiftId, Actor = actor, CreatedAt = now };
}
