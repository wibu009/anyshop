namespace AnyShop.Modules.Inventory.Domain.Stock;

/// <summary>
/// What is left of a batch at one location. Like a level, it is the sum of its entries in the ledger, and all batches of a
/// product together are its level. The variant must be locked before it changes.
/// </summary>
public sealed class StockBatch
{
    private StockBatch()
    {
    }

    public Guid Id { get; private set; }
    public Guid VariantId { get; private set; }
    public Guid LocationId { get; private set; }

    /// <summary>What is printed on the box. Empty if there is nothing.</summary>
    public string Code { get; private set; } = null!;

    /// <summary>The last day on which somebody may sell it.</summary>
    public DateOnly ExpiresOn { get; private set; }

    /// <summary>Below zero if more left than ever arrived, for example in a kitchen.</summary>
    public decimal OnHand { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static StockBatch Create(Guid variantId, Guid locationId, string code, DateOnly expiresOn, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), VariantId = variantId, LocationId = locationId, Code = code, ExpiresOn = expiresOn, CreatedAt = now };

    public bool IsExpired(DateOnly today) => ExpiresOn < today;

    /// <summary>Somebody read the box again.</summary>
    public void Correct(string code, DateOnly expiresOn) => (Code, ExpiresOn) = (code, expiresOn);

    public void Move(decimal quantity) => OnHand += quantity;
}
