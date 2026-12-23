using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

public static class ProductTypeErrors
{
    public static readonly Error NotChosen = Error.InvalidField("productTypeId", "Choose a product type.");

    public static Error NameTaken(string name) =>
        Error.InvalidField("name", $"A product type named \"{name}\" already exists.");
}
