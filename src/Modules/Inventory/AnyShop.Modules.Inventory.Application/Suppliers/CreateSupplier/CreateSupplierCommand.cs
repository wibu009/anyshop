using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Suppliers.CreateSupplier;

public sealed record CreateSupplierCommand(string? Name, string? Phone, string? Note) : ICommand<SupplierResponse>;
