using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Domain.WriteOffs;

/// <summary>Goods that can no longer be sold. Never edited.</summary>
public sealed class StockWriteOff
{
    private readonly List<StockWriteOffLine> _lines = [];

    private StockWriteOff()
    {
    }

    public Guid Id { get; private set; }
    public Guid LocationId { get; private set; }
    public WriteOffReason Reason { get; private set; }
    public string? Note { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public IReadOnlyCollection<StockWriteOffLine> Lines => _lines;

    public static StockWriteOff Create(
        Guid id, Guid locationId, WriteOffReason reason, string? note, IEnumerable<StockWriteOffLine> lines, Actor actor,
        string fingerprint, DateTimeOffset now)
    {
        var writeOff = new StockWriteOff
        {
            Id = id, LocationId = locationId, Reason = reason, Note = note, CreatedAt = now, Actor = actor, Fingerprint = fingerprint,
        };
        writeOff._lines.AddRange(lines);
        return writeOff;
    }
}
