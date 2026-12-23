namespace AnyShop.Modules.Inventory.Domain.Counts;

public sealed class StockCountLine
{
    private StockCountLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid StockCountId { get; private set; }
    public Guid VariantId { get; private set; }

    /// <summary>What the ledger said when counting started.</summary>
    public decimal Expected { get; private set; }

    /// <summary>Empty until someone counted it. Lines that nobody counted change nothing.</summary>
    public decimal? Counted { get; private set; }

    /// <summary>The serial numbers that were expected, if the variant has them.</summary>
    public IReadOnlyList<string>? ExpectedSerials { get; private set; }
    public IReadOnlyList<string>? CountedSerials { get; private set; }

    /// <summary>What posting changed.</summary>
    public decimal? Difference { get; private set; }

    public static StockCountLine Expect(Guid variantId, decimal expected, IReadOnlyList<string>? serials) =>
        new() { Id = Guid.CreateVersion7(), VariantId = variantId, Expected = expected, ExpectedSerials = serials };

    public void Count(decimal quantity) => Counted = quantity;

    public void Count(IReadOnlyList<string> serials) => (Counted, CountedSerials) = (serials.Count, serials);

    /// <summary>Nobody counted it after all.</summary>
    public void Clear() => (Counted, CountedSerials) = (null, null);

    public void Post(decimal difference) => Difference = difference;
}
