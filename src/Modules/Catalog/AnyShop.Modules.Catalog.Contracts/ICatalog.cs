using System.Collections.ObjectModel;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>What other modules may use from the catalog.</summary>
public interface ICatalog
{
    /// <summary>The current values of all given variants, and of the parts of bundles (rule 2.17). Refused if one of them does not exist.</summary>
    Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> GetVariantsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>
    /// Locks the variants until the transaction ends and returns their current values. Every operation that
    /// changes stock calls this first. The result also has the ingredients of what is made to order (rule 2.15), locked in
    /// the same step. This also protects the stock levels, the units and the average cost.
    /// </summary>
    Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> LockVariantsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>The active variant with this barcode, or else the one with this SKU.</summary>
    Task<VariantInfo?> FindByCodeAsync(string code, CancellationToken ct);

    /// <summary>The active variants with these SKUs. Unknown ones are missing.</summary>
    Task<IReadOnlyDictionary<string, Guid>> FindBySkusAsync(IReadOnlyCollection<string> skus, CancellationToken ct);

    /// <summary>Everything that the shop has ever sold, with its barcode, for a till without a connection.</summary>
    Task<IReadOnlyList<(VariantInfo Variant, string? Barcode)>> GetAllAsync(CancellationToken ct);

    /// <summary>The names of the given products with an SKU, because two can have the same name. Unknown ones are missing.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>Which of these variants are made when somebody orders them. Null means all variants.</summary>
    Task<IReadOnlyList<Guid>> GetWithoutStockAsync(IReadOnlyCollection<Guid>? ids, CancellationToken ct);

    /// <summary>What customers can order before the goods are there (rule 5.26).</summary>
    Task<IReadOnlyDictionary<Guid, Preorder>> GetPreordersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>The bundles among these variants, with their parts (rule 2.17). One without parts is missing.</summary>
    /// <param name="ids">Null for all.</param>
    Task<ILookup<Guid, (Guid PartId, decimal Amount)>> GetBundlesAsync(IReadOnlyCollection<Guid>? ids, CancellationToken ct);

    /// <summary>Changes the moving average cost. The variant must be locked. The caller saves the change.</summary>
    Task SetAverageCostAsync(Guid variantId, decimal averageCost, CancellationToken ct);

    /// <summary>What guests can order at a table: everything that customers may see, except pieces with a serial number and what somebody has to weigh first.</summary>
    Task<IReadOnlyList<MenuProduct>> GetMenuAsync(Guid locationId, CancellationToken ct);
}

/// <param name="Group">The category, or the kind of product if it has none.</param>
/// <param name="Variants">At least one.</param>
public sealed record MenuProduct(Guid Id, string Name, string Description, string Group, Guid? ImageId, IReadOnlyList<ExtraGroupInfo> Extras, bool TakesNote, IReadOnlyList<MenuVariant> Variants);

/// <param name="Price">What it costs at the counter now.</param>
public sealed record MenuVariant(Guid Id, string Options, decimal Price);
