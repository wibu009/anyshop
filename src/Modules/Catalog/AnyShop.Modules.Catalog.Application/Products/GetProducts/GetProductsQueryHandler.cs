using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Products.GetProducts;

internal sealed class GetProductsQueryHandler(IReadDb db, ICurrentAccess access, SalePrices sales) : IQueryHandler<GetProductsQuery, IReadOnlyList<ProductResponse>>
{
    public async Task<Result<IReadOnlyList<ProductResponse>>> HandleAsync(GetProductsQuery query, CancellationToken ct)
    {
        var seesCosts = access.Get().Has(Permission.ViewCosts);
        var products = await db.Query<Product>()
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new { p.Type.Key, Response = new ProductResponse(p.Id, p.ProductTypeId, p.Name, p.Attributes,
                p.Variants.OrderBy(v => v.Position)
                    .Select(v => new VariantResponse(
                        v.Id, v.Sku, v.Price, seesCosts ? v.AverageCost : null, v.OptionValues, v.Barcode, v.IsArchived, null, v.Weight)).ToList(), p.Description, p.IsOnline,
                p.ImageIds, p.Slug, p.CategoryId, p.PreorderMost, p.ExpectedOn) })
            .ToListAsync(ct);
        var sale = await sales.LoadAsync(ct);
        return products.ConvertAll(p => p.Response with
        {
            Variants = [.. p.Response.Variants.Select(v => sale.AtCounter(v.Price, p.Key, p.Response.Id) is var price && price < v.Price ? v with { SalePrice = price } : v)],
        });
    }
}
