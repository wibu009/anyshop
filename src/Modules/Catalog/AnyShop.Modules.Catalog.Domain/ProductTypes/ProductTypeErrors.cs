using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

public static class ProductTypeErrors
{
    public static readonly Error NotChosen = Error.InvalidField("productTypeId", "Choose a product type.");

    public static Error Archived(string name) =>
        Error.InvalidField("productTypeId", $"The product type \"{name}\" is archived, so it cannot get new products.");
}
