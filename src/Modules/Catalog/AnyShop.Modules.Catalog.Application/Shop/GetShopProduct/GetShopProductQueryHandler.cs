using AnyShop.Modules.Catalog.Domain.Prices;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.Recipes;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Shop.GetShopProduct;

internal sealed class GetShopProductQueryHandler(IReadDb db, IWebShop shop, IAvailability availability, SalePrices sales, RecipeBook recipes, ShownRatings reviews) : IQueryHandler<GetShopProductQuery, ShopProductResponse>
{
    public async Task<Result<ShopProductResponse>> HandleAsync(GetShopProductQuery query, CancellationToken ct)
    {
        if (!await shop.IsVisibleAsync(ct))
        {
            return ShopErrors.Closed;
        }

        var product = query.Slug.Contains('\0') ? null : await db.Query<Product>().Include(p => p.Type).Include(p => p.Variants).SingleOrDefaultAsync(p => p.Slug == query.Slug && p.IsOnline, ct);
        var variants = product?.Variants.Where(v => !v.IsArchived).OrderBy(v => v.Position).ToList() ?? [];
        if (variants.Count == 0)
        {
            return ShopErrors.ProductNotFound;
        }

        var type = product!.Type;
        var sale = await sales.LoadAsync(ct);
        var most = await shop.GetMostPiecesAsync(ct);
        var available = await availability.GetAsync([.. variants.Select(v => v.Id)], ct);
        var preorders = await availability.GetPreordersAsync([.. variants.Select(v => v.Id)], ct);
        var parts = type.TrackingMode == TrackingMode.Bundle ? await recipes.LoadAsync(variants, [], ct) : LoadedRecipes.None;
        var ids = variants.ConvertAll(v => v.Id);
        var steps = (await db.Query<SpecialPrice>().Where(p => ids.Contains(p.VariantId) && p.LocationId == null && p.GroupId == null).OrderBy(p => p.FromQuantity).ToListAsync(ct)).ToLookup(p => p.VariantId);
        return new ShopProductResponse(product.Id, product.Slug!, product.Name, product.Description, type.Key, type.Name, product.ImageIds,
            [.. type.Attributes.Where(a => !a.IsArchived && product.Attributes[a.Key] is not null).Select(a => new ShopFact(a.Name, Show(product.Attributes[a.Key]!)))],
            [
                .. type.Options.Select(o =>
                {
                    var used = variants.Select(v => v.OptionValues.GetValueOrDefault(o.Key)).OfType<string>().Distinct().ToList();
                    return new ShopOption(o.Key, o.Name, [.. o.Values.Where(used.Contains).Concat(used.Except(o.Values))]);
                }).Where(o => o.Values.Count > 0),
            ],
            variants.ConvertAll(v =>
            {
                var (price, inStock, preorder) = (sale.InWebShop(v.Price, type.Key, product.Id), available.GetValueOrDefault(v.Id), preorders.GetValueOrDefault(v.Id));
                var left = inStock + (preorder?.Most ?? 0);
                return new ShopVariant(v.Id, v.OptionValues, price, price < v.Price ? v.Price : null, Math.Min(most, left), left < most,
                    [.. parts.Of(v).Select(p => new ShopPart(p.Name, p.Amount))], inStock > 0 ? null : preorder?.ExpectedOn, StepsOf(steps[v.Id].Where(s => s.FromQuantity <= most * variants.Count), price));
            }), type.DescribeExtras(), type.TrackingMode == TrackingMode.None || type.Extras.Count > 0, type.Unit,
            (await reviews.GetAsync([product.Id], ct)).GetValueOrDefault(product.Id));
    }

    /// <summary>Only those that make it cheaper than the step before.</summary>
    private static IReadOnlyList<ShopStep> StepsOf(IEnumerable<SpecialPrice> prices, decimal price)
    {
        var steps = new List<ShopStep>();
        foreach (var step in prices.Where(p => p.Price < price))
        {
            if (steps.Count == 0 || step.Price < steps[^1].Price)
            {
                steps.Add(new ShopStep(step.FromQuantity, step.Price));
            }
        }

        return steps;
    }

    private static string Show(JsonNode value) => value.GetValueKind() switch
    {
        JsonValueKind.True => "Yes",
        JsonValueKind.False => "No",
        JsonValueKind.Number => DecimalText.Format(value.GetValue<decimal>()),
        _ => value.ToString(),
    };
}
