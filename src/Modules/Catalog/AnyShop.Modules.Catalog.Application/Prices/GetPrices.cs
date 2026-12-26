using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Prices;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Prices;

/// <summary>The special prices of one product (rule 2.18), for whoever changes them.</summary>
[Requires(Permission.ManageProducts)]
public sealed record GetSpecialPricesQuery(Guid ProductId) : IQuery<IReadOnlyList<SpecialPriceResponse>>;

/// <param name="From">0 for any quantity.</param>
public sealed record SpecialPriceResponse(Guid VariantId, Guid? LocationId, Guid? GroupId, decimal From, decimal Price);

/// <summary>What is on the shelf of a location, where it is not the normal price.</summary>
[Requires(Permission.Sell, Permission.ManageProducts, Permission.ReceiveGoods)]
public sealed record GetShelfPricesQuery(Guid LocationId) : IQuery<IReadOnlyList<ShelfPrice>>;

public sealed record ShelfPrice(Guid VariantId, decimal Price);

internal sealed class GetSpecialPricesQueryHandler(IReadDb db) : IQueryHandler<GetSpecialPricesQuery, IReadOnlyList<SpecialPriceResponse>>
{
    public async Task<Result<IReadOnlyList<SpecialPriceResponse>>> HandleAsync(GetSpecialPricesQuery query, CancellationToken ct) =>
        await db.Query<SpecialPrice>().Where(p => db.Query<Variant>().Any(v => v.Id == p.VariantId && v.ProductId == query.ProductId))
            .OrderBy(p => p.VariantId).ThenBy(p => p.GroupId).ThenBy(p => p.FromQuantity).ThenBy(p => p.LocationId)
            .Select(p => new SpecialPriceResponse(p.VariantId, p.LocationId, p.GroupId, p.FromQuantity, p.Price)).ToListAsync(ct);
}

internal sealed class GetShelfPricesQueryHandler(IReadDb db, ICatalog catalog, IPriceList prices, ICurrentAccess access) : IQueryHandler<GetShelfPricesQuery, IReadOnlyList<ShelfPrice>>
{
    public async Task<Result<IReadOnlyList<ShelfPrice>>> HandleAsync(GetShelfPricesQuery query, CancellationToken ct)
    {
        if (!access.Get().CanUse(query.LocationId))
        {
            return AccessErrors.NotAllowed;
        }

        var ids = await db.Query<SpecialPrice>().Where(p => p.LocationId == query.LocationId).Select(p => p.VariantId).ToListAsync(ct);
        var variants = await catalog.GetVariantsAsync(ids, ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var found = await prices.GetAsync([.. ids.Select(id => new PricedQuantity(variants.Value[id], 0))], new PricePlace(query.LocationId), ct);
        return Result.From<IReadOnlyList<ShelfPrice>>([.. found.Select(p => new ShelfPrice(p.Key, p.Value))]);
    }
}
