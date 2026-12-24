using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Offline;

public enum OfflineSaleStatus
{
    /// <summary>It is an order like any other.</summary>
    Recorded,

    /// <summary>It is not in the books yet. A person decides (rule 8.5).</summary>
    Waiting,

    /// <summary>A person decided that this sale never happened.</summary>
    Rejected,
}

/// <summary>
/// What a till sent after the connection came back. The sale already happened, so nothing is refused: what does not fit
/// is written down for a person (rule 8.1). Its order has the same ID.
/// </summary>
public sealed class OfflineSale
{
    private OfflineSale()
    {
    }

    public Guid Id { get; private set; }
    public Guid TillId { get; private set; }

    /// <summary>The number on the receipt of the customer.</summary>
    public string Number { get; private set; } = null!;
    public decimal Total { get; private set; }

    /// <summary>What the clock of the till said.</summary>
    public DateTimeOffset SoldAt { get; private set; }

    /// <summary>Who was signed in at the till. The server cannot check it.</summary>
    public Guid SoldBy { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public Actor ReceivedBy { get; private set; } = null!;

    /// <summary>Exactly what the till sent, as JSON.</summary>
    public string Content { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public OfflineSaleStatus Status { get; private set; }

    /// <summary>What does not fit, in words. Nothing if the sale is as any other.</summary>
    public IReadOnlyList<string> Problems { get; private set; } = [];
    public DateTimeOffset? ReviewedAt { get; private set; }
    public Actor? ReviewedBy { get; private set; }
    public string? ReviewNote { get; private set; }

    /// <summary>The person who was signed in at the till.</summary>
    public Actor Seller => ReceivedBy.Id == SoldBy ? ReceivedBy : new Actor(ActorType.Human, SoldBy, OnBehalfOfId: null);

    public bool NeedsReview => ReviewedAt is null && (Status == OfflineSaleStatus.Waiting || Problems.Count > 0);

    public static OfflineSale Receive(
        Guid id, Guid tillId, string number, decimal total, DateTimeOffset soldAt, Guid soldBy, string content, string fingerprint, Actor actor,
        DateTimeOffset now) =>
        new()
        {
            Id = id, TillId = tillId, Number = number, Total = total, SoldAt = soldAt, SoldBy = soldBy, Content = content, Fingerprint = fingerprint,
            ReceivedAt = now, ReceivedBy = actor, Status = OfflineSaleStatus.Waiting,
        };

    /// <summary>It became an order.</summary>
    public void Record(IReadOnlyList<string> problems) => (Status, Problems) = (OfflineSaleStatus.Recorded, problems);

    /// <summary>A person let it into the books, and nothing about it was left to look at.</summary>
    public void Settle(Actor actor, DateTimeOffset now) => (ReviewedAt, ReviewedBy) = (now, actor);

    /// <summary>It stays out of the books until a person decides.</summary>
    public void Hold(string problem) => Problems = [problem];

    public Result Review(bool isReal, string? note, Actor actor, DateTimeOffset now)
    {
        if (!NeedsReview)
        {
            return OfflineErrors.Reviewed;
        }

        if (!isReal && Status == OfflineSaleStatus.Recorded)
        {
            return OfflineErrors.InTheBooks;
        }

        ReviewNote = note ?? ReviewNote;
        if (isReal && Status == OfflineSaleStatus.Waiting)
        {
            // The caller records it now. If that shows problems, the sale stays in the list, so somebody sees them.
            return Result.Success;
        }

        Status = isReal ? Status : OfflineSaleStatus.Rejected;
        (ReviewedAt, ReviewedBy) = (now, actor);
        return Result.Success;
    }
}
