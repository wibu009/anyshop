using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Domain.GoodsReceipts;

public sealed class GoodsReceipt
{
    private readonly List<GoodsReceiptLine> _lines = [];

    private GoodsReceipt()
    {
    }

    public Guid Id { get; private set; }
    public Guid LocationId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public IReadOnlyCollection<GoodsReceiptLine> Lines => _lines;

    public static GoodsReceipt Create(
        Guid id, Guid locationId, IEnumerable<GoodsReceiptLine> lines, Actor actor, string fingerprint, DateTimeOffset now)
    {
        var receipt = new GoodsReceipt
        {
            Id = id, LocationId = locationId, CreatedAt = now, Actor = actor, Fingerprint = fingerprint,
        };
        receipt._lines.AddRange(lines);
        return receipt;
    }
}
