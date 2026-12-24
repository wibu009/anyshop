using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Suppliers.GetSuppliers;

[Requires(Permission.ReceiveGoods, Permission.PaySuppliers, Permission.KeepBooks)]
public sealed record GetSuppliersQuery : IQuery<IReadOnlyList<SupplierResponse>>;
