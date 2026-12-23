using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Shop.GetKinds;

internal sealed class GetKindsQueryHandler(IReadDb db, IWebShop shop) : IQueryHandler<GetKindsQuery, IReadOnlyList<KindResponse>>
{
    private const int MaxValues = 30;

    public async Task<Result<IReadOnlyList<KindResponse>>> HandleAsync(GetKindsQuery query, CancellationToken ct)
    {
        if (!await shop.IsVisibleAsync(ct))
        {
            return ShopErrors.Closed;
        }

        var types = await db.Query<ProductType>().OrderBy(t => t.Name).ToListAsync(ct);
        var products = await db.Query<Product>().Where(p => p.IsOnline && p.Variants.Any(v => !v.IsArchived))
            .Select(p => new { p.ProductTypeId, p.Facets }).ToListAsync(ct);
        var facets = products.ToLookup(p => p.ProductTypeId, p => p.Facets);
        return types.Where(t => facets[t.Id].Any()).Select(t =>
        {
            // Only what products really have, so no filter leads to an empty page.
            var used = facets[t.Id].SelectMany(f => f).Distinct().ToList();
            return new KindResponse(t.Key, t.Name, facets[t.Id].Count(),
            [
                .. t.Options.Where(o => !o.IsArchived).Select(o => Filter($"o:{o.Key}", o.Name, o.Values, used)),
                .. t.Attributes.Where(a => !a.IsArchived && a.Kind == AttributeKind.Choice).Select(a => Filter($"a:{a.Key}", a.Name, a.Choices, used)),
            ]);
        }).Select(k => k with { Filters = [.. k.Filters.Where(f => f.Values.Count > 1)] }).ToList();
    }

    /// <summary>In the order of the product type, such as S, M, L, and then everything else.</summary>
    private static FilterResponse Filter(string key, string name, IReadOnlyList<string> order, List<string> used)
    {
        var values = used.Where(f => f.StartsWith($"{key}=", StringComparison.Ordinal)).Select(f => f[(key.Length + 1)..]).ToList();
        return new FilterResponse(key, name, [.. order.Where(values.Contains).Concat(values.Except(order).Order(StringComparer.Ordinal)).Take(MaxValues)]);
    }
}
