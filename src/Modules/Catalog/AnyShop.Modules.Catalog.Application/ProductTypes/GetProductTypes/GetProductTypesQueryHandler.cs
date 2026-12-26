using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.ProductTypes.GetProductTypes;

internal sealed class GetProductTypesQueryHandler(IReadDb db)
    : IQueryHandler<GetProductTypesQuery, IReadOnlyList<ProductTypeResponse>>
{
    public async Task<Result<IReadOnlyList<ProductTypeResponse>>> HandleAsync(GetProductTypesQuery query, CancellationToken ct) =>
        await db.Query<ProductType>()
            .OrderBy(t => t.Name)
            .Select(t => new ProductTypeResponse(t.Id, t.Key, t.Name, t.TrackingMode.ToString(), t.Attributes, t.IsArchived, t.TaxRate, t.Options, t.Extras, t.IsIngredient, t.Unit, t.WarrantyMonths))
            .ToListAsync(ct);
}
