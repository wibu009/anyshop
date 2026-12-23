using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Suppliers.GetSuppliers;

public sealed record GetSuppliersQuery : IQuery<IReadOnlyList<SupplierResponse>>;
