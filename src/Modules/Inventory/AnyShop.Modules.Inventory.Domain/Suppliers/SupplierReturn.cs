using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Domain.Suppliers;

/// <summary>Goods that went back to a supplier. The shop owes less for it. Never edited.</summary>
public sealed class SupplierReturn
{
    private readonly List<SupplierReturnLine> _lines = [];

    private SupplierReturn()
    {
    }

    public Guid Id { get; private set; }
    public Guid SupplierId { get; private set; }
    public Guid LocationId { get; private set; }

    /// <summary>What the supplier gives for the goods. It can be another amount than what they cost.</summary>
    public decimal Credit { get; private set; }
    public string? Note { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public IReadOnlyCollection<SupplierReturnLine> Lines => _lines;

    public static SupplierReturn Create(
        Guid id, Guid supplierId, Guid locationId, decimal credit, string? note, IEnumerable<SupplierReturnLine> lines, Actor actor, string fingerprint, DateTimeOffset now)
    {
        var back = new SupplierReturn
        {
            Id = id, SupplierId = supplierId, LocationId = locationId, Credit = credit, Note = note, Actor = actor, Fingerprint = fingerprint, CreatedAt = now,
        };
        back._lines.AddRange(lines);
        return back;
    }
}

public sealed class SupplierReturnLine
{
    private SupplierReturnLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid SupplierReturnId { get; private set; }
    public Guid VariantId { get; private set; }
    public Guid? UnitId { get; private set; }
    public decimal Quantity { get; private set; }

    /// <summary>What one piece cost the shop.</summary>
    public decimal UnitCost { get; private set; }

    public static SupplierReturnLine Create(Guid variantId, Guid? unitId, decimal quantity, decimal unitCost) =>
        new() { Id = Guid.CreateVersion7(), VariantId = variantId, UnitId = unitId, Quantity = quantity, UnitCost = unitCost };
}
