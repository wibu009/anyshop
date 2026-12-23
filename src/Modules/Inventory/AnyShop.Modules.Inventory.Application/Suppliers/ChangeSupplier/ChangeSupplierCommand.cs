using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Suppliers.ChangeSupplier;

public sealed record ChangeSupplierCommand(Guid Id, string? Name, string? Phone, string? Note, bool IsArchived) : ICommand<SupplierResponse>;
