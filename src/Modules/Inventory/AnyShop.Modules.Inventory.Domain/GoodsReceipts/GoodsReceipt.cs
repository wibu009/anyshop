using AnyShop.Common.Domain;
using AnyShop.Modules.Accounting.Contracts;

namespace AnyShop.Modules.Inventory.Domain.GoodsReceipts;

public sealed class GoodsReceipt
{
    private readonly List<GoodsReceiptLine> _lines = [];

    private GoodsReceipt()
    {
    }

    public Guid Id { get; private set; }
    public Guid LocationId { get; private set; }
    public Guid? SupplierId { get; private set; }

    /// <summary>The number on the supplier's own document.</summary>
    public string? SupplierReference { get; private set; }

    /// <summary>
    /// How the supplier got the money when the goods arrived. Empty for receipts from before AnyShop knew about it: they are no
    /// debt, because nobody wrote down whether they were paid.
    /// </summary>
    public PaymentSource? PaidFrom { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public IReadOnlyCollection<GoodsReceiptLine> Lines => _lines;

    public static GoodsReceipt Create(
        Guid id, Guid locationId, Guid? supplierId, string? supplierReference, IEnumerable<GoodsReceiptLine> lines, Actor actor,
        string fingerprint, DateTimeOffset now, PaymentSource? paidFrom = null)
    {
        var receipt = new GoodsReceipt
        {
            Id = id, LocationId = locationId, SupplierId = supplierId, SupplierReference = supplierReference, CreatedAt = now,
            Actor = actor, Fingerprint = fingerprint, PaidFrom = paidFrom,
        };
        receipt._lines.AddRange(lines);
        return receipt;
    }
}
