using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Domain.Transfers;

/// <summary>
/// Goods on their way from one location to another (rule 3.7). They are sent, and later somebody says what arrived. In
/// between, they belong to neither of the two.
/// </summary>
public sealed class StockTransfer
{
    private readonly List<StockTransferLine> _lines = [];

    private StockTransfer()
    {
    }

    public Guid Id { get; private set; }
    public Guid FromId { get; private set; }
    public Guid ToId { get; private set; }
    public string? Note { get; private set; }
    public DateTimeOffset SentAt { get; private set; }
    public Actor SentBy { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;

    /// <summary>Empty while the goods are on their way.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }
    public Actor? ClosedBy { get; private set; }

    /// <summary>The goods came back to where they started.</summary>
    public bool CameBack { get; private set; }
    public IReadOnlyCollection<StockTransferLine> Lines => _lines;

    public static StockTransfer Send(
        Guid id, Guid fromId, Guid toId, string? note, IEnumerable<StockTransferLine> lines, Actor actor, string fingerprint, DateTimeOffset now)
    {
        var transfer = new StockTransfer { Id = id, FromId = fromId, ToId = toId, Note = note, SentAt = now, SentBy = actor, Fingerprint = fingerprint };
        transfer._lines.AddRange(lines);
        return transfer;
    }

    /// <param name="arrived">How much of each line is there. The rest got lost.</param>
    public void Receive(IReadOnlyDictionary<Guid, decimal> arrived, bool cameBack, Actor actor, DateTimeOffset now)
    {
        foreach (var line in _lines)
        {
            line.Receive(arrived.GetValueOrDefault(line.Id, line.Quantity));
        }

        (CameBack, ClosedBy, ClosedAt) = (cameBack, actor, now);
    }
}
