using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Suppliers.CreateSupplier;

[Requires(Permission.ReceiveGoods)]
public sealed record CreateSupplierCommand(string? Name, string? Phone, string? Note) : ICommand<SupplierResponse>;
