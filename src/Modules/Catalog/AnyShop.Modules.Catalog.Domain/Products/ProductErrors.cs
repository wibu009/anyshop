using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Domain.Products;

public static class ProductErrors
{
    public static readonly Error ProductNotFound = Error.NotFound("This product does not exist.");

    public static readonly Error VariantNotFound = Error.NotFound("This product no longer exists.");

    public static readonly Error VariantInRequestNotFound =
        Error.NotFound("A product in this request no longer exists. Reload the page and try again.");

    public static readonly Error NoNewVariants = Error.Conflict("no_new_variants", "The product already has all of these variants.");

    public static readonly Error BarcodeTaken = Error.InvalidField("barcode", "Another active product already has this barcode.");

    public static Error TooManyVariants(int max) => Error.InvalidField("options", $"A product can have at most {max} variants.");

    public static Error SkuTooLong(string sku) =>
        Error.InvalidField("sku", $"The SKU \"{sku}\" would be longer than 64 characters. Use a shorter SKU for the product.");

    public static Error SkuTaken(Product product) => Error.InvalidField("sku", product.Variants.Count == 1
        ? $"The SKU \"{product.Sku}\" is already in use."
        : $"One of the SKUs that start with \"{product.Sku}\" is already in use.");
}
