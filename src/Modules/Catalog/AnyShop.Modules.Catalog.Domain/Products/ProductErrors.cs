using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Domain.Products;

public static class ProductErrors
{
    public static readonly Error VariantNotFound = Error.NotFound("This product no longer exists.");

    public static readonly Error VariantInRequestNotFound =
        Error.NotFound("A product in this request no longer exists. Reload the page and try again.");

    public static Error SkuTaken(string sku) => Error.InvalidField("sku", $"The SKU \"{sku}\" is already in use.");
}
