using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Suppliers;

public static class SupplierErrors
{
    public static readonly Error NotFound = Error.NotFound("This supplier does not exist.");

    public static readonly Error NotChosen = Error.InvalidField("supplierId", "Choose an active supplier, or none.");
}
