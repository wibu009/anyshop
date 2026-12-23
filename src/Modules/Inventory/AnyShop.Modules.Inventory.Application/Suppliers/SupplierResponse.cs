using AnyShop.Modules.Inventory.Domain.Suppliers;

namespace AnyShop.Modules.Inventory.Application.Suppliers;

public sealed record SupplierResponse(Guid Id, string Name, string? Phone, string? Note, bool IsArchived)
{
    internal static SupplierResponse From(Supplier s) => new(s.Id, s.Name, s.Phone, s.Note, s.IsArchived);
}
