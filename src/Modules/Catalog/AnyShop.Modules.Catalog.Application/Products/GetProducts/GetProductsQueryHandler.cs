using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Products.GetProducts;

internal sealed class GetProductsQueryHandler(IReadDb db) : IQueryHandler<GetProductsQuery, IReadOnlyList<ProductResponse>>
{
    public async Task<Result<IReadOnlyList<ProductResponse>>> HandleAsync(GetProductsQuery query, CancellationToken ct) =>
        await db.Query<Product>()
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new ProductResponse(p.Id, p.ProductTypeId, p.Name, p.Attributes,
                p.Variants.OrderBy(v => v.Id)
                    .Select(v => new VariantResponse(v.Id, v.Sku, v.Price, v.AverageCost, v.OptionValues, v.Barcode, v.IsArchived)).ToList()))
            .ToListAsync(ct);
}
