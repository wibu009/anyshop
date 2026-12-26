using System.Collections.ObjectModel;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Catalog.Application.Shop;

/// <summary>The stars next to a product, as long as the shop uses reviews.</summary>
internal sealed class ShownRatings(IProductRatings ratings, ISettings settings)
{
    public async Task<IReadOnlyDictionary<Guid, ProductRating>> GetAsync(IReadOnlyCollection<Guid> productIds, CancellationToken ct) =>
        await settings.GetAsync(ShopFormat.UsesReviews, ct) ? await ratings.GetAsync(productIds, ct) : ReadOnlyDictionary<Guid, ProductRating>.Empty;
}
