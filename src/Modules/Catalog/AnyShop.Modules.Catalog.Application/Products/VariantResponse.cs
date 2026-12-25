using AnyShop.Common.Application.Access;
using AnyShop.Modules.Catalog.Domain.Products;
using System.Collections.ObjectModel;

namespace AnyShop.Modules.Catalog.Application.Products;

/// <param name="AverageCost">Empty for people who may not see costs.</param>
/// <param name="SalePrice">What it costs at the counter now, if an event makes it cheaper.</param>
/// <param name="Weight">Grams of one piece with its box. Empty if nobody knows it.</param>
/// <param name="Options">The value of each option by its key.</param>
public sealed record VariantResponse(
    Guid Id, string Sku, decimal Price, decimal? AverageCost, IReadOnlyDictionary<string, string> Options, string? Barcode, bool IsArchived,
    decimal? SalePrice = null, int? Weight = null)
{
    internal static VariantResponse From(Variant variant, Access access) =>
        new(variant.Id, variant.Sku, variant.Price, access.Has(Permission.ViewCosts) ? variant.AverageCost : null, variant.OptionValues, variant.Barcode, variant.IsArchived, Weight: variant.Weight);
}
