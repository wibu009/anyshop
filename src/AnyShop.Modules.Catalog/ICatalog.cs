using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog;

public sealed record VariantInfo(Guid Id, string ProductName, string Sku, decimal Price);

/// <summary>What other modules may use from the catalog.</summary>
public interface ICatalog
{
    Task<IReadOnlyDictionary<Guid, VariantInfo>> GetVariantsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>
    /// Locks the variants until the transaction ends and returns their current values. Every operation that
    /// changes stock calls this first. Rows are locked in ID order, so two operations cannot deadlock (rule 3.5).
    /// </summary>
    Task<IReadOnlyDictionary<Guid, VariantInfo>> LockVariantsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
}

internal sealed class CatalogService(AnyShopDbContext db) : ICatalog
{
    public async Task<IReadOnlyDictionary<Guid, VariantInfo>> GetVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var variants = await db.Set<Variant>()
            .Where(v => ids.Contains(v.Id))
            .Select(v => new VariantInfo(v.Id, v.Product.Name, v.Sku, v.Price))
            .ToDictionaryAsync(v => v.Id, ct);

        if (ids.Any(id => !variants.ContainsKey(id)))
        {
            throw RuleException.NotFound("A product in this request no longer exists. Reload the page and try again.");
        }

        return variants;
    }

    public async Task<IReadOnlyDictionary<Guid, VariantInfo>> LockVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        db.RequireTransaction();
        var wanted = ids.ToArray();
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM variants WHERE id = ANY({wanted}) ORDER BY id FOR NO KEY UPDATE", ct);
        // A new statement sees everything committed before the locks were granted.
        return await GetVariantsAsync(ids, ct);
    }
}
