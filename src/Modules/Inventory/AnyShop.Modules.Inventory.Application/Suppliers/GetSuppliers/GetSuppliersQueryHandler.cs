using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Domain.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Suppliers.GetSuppliers;

internal sealed class GetSuppliersQueryHandler(IReadDb db) : IQueryHandler<GetSuppliersQuery, IReadOnlyList<SupplierResponse>>
{
    public async Task<Result<IReadOnlyList<SupplierResponse>>> HandleAsync(GetSuppliersQuery query, CancellationToken ct) =>
        await db.Query<Supplier>().OrderBy(s => s.Name).ThenBy(s => s.Id)
            .Select(s => new SupplierResponse(s.Id, s.Name, s.Phone, s.Note, s.IsArchived)).ToListAsync(ct);
}
