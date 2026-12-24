using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Domain.Products;

/// <summary>A file that somebody imported. It also makes sure that repeating the request does nothing.</summary>
public sealed class ProductImport
{
    private ProductImport()
    {
    }

    public Guid Id { get; private set; }
    public string FileName { get; private set; } = null!;
    public int NewProducts { get; private set; }
    public int NewVariants { get; private set; }

    /// <summary>Products and variants that were there already and got something new.</summary>
    public int Changes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static ProductImport Create(Guid id, string fileName, int newProducts, int newVariants, int changes, Actor actor, DateTimeOffset now) =>
        new() { Id = id, FileName = fileName, NewProducts = newProducts, NewVariants = newVariants, Changes = changes, Actor = actor, CreatedAt = now };
}

public interface IProductImportRepository
{
    Task<ProductImport?> FindAsync(Guid id, CancellationToken ct);
    void Add(ProductImport import);
}
