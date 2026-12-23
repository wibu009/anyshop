using System.Collections.ObjectModel;
using AnyShop.Modules.Catalog.Domain.Products;

namespace AnyShop.Modules.Catalog.Application.Products;

/// <param name="Options">The value of each option by its key.</param>
public sealed record VariantResponse(
    Guid Id, string Sku, decimal Price, decimal AverageCost, IReadOnlyDictionary<string, string> Options, string? Barcode, bool IsArchived)
{
    internal static VariantResponse From(Variant variant) =>
        new(variant.Id, variant.Sku, variant.Price, variant.AverageCost, variant.OptionValues, variant.Barcode, variant.IsArchived);
}
