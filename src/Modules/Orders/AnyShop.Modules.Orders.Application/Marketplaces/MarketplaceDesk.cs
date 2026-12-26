using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Marketplaces;

namespace AnyShop.Modules.Orders.Application.Marketplaces;

/// <summary>Writes down what a marketplace said about the connection, the goods and the stock. Every step is one transaction.</summary>
internal sealed class MarketplaceDesk(IMarketplaceRepository marketplaces, MarketplaceAccounts accounts, ICatalog catalog, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public Task RenewAsync(Guid shopId, MarketTokens tokens, CancellationToken ct) => ChangeAsync(shopId, shop => shop.Renew(accounts.Close(shopId, tokens), tokens.EndAt), ct);

    public Task DoubtTokensAsync(Guid shopId, CancellationToken ct) => ChangeAsync(shopId, shop => shop.DoubtTokens(), ct);

    public Task NoticeAsync(Guid shopId, string problem, bool isLockedOut, CancellationToken ct) => ChangeAsync(shopId, shop =>
    {
        if (isLockedOut)
        {
            shop.LockOut(problem);
        }
        else
        {
            shop.Notice(problem);
        }
    }, ct);

    public Task KnowOrdersAsync(Guid shopId, DateTimeOffset until, CancellationToken ct) => ChangeAsync(shopId, shop =>
    {
        shop.KnowOrders(until);
        shop.Hear(clock.GetUtcNow());
    }, ct);

    public Task SaveListingsAsync(Guid shopId, IReadOnlyList<MarketListing> found, CancellationToken ct) => unitOfWork.InTransactionAsync<bool>($"marketplace:{shopId}", async () =>
    {
        if (await marketplaces.LockAsync(shopId, ct) is not { RemovedAt: null } shop)
        {
            return false;
        }

        var known = (await marketplaces.GetListingsAsync(shopId, ct)).ToDictionary(l => (l.ItemId, l.ModelId));
        // The SKU is what both shops have in common. Two variants never have the same one here.
        var variants = await catalog.FindBySkusAsync([.. found.Select(f => f.Sku).OfType<string>().Distinct()], ct);
        foreach (var one in found.DistinctBy(f => (f.ItemId, f.ModelId)))
        {
            if (!known.Remove((one.ItemId, one.ModelId), out var listing))
            {
                marketplaces.Add(listing = MarketplaceListing.Create(shopId, one.ItemId, one.ModelId));
            }

            listing.Read(one.Title, one.Sku, one.Sku is not null && variants.TryGetValue(one.Sku, out var id) ? id : null);
        }

        foreach (var gone in known.Values)
        {
            gone.Disappear();
        }

        shop.ReadListings(clock.GetUtcNow());
        return true;
    }, ct);

    /// <param name="refused">The variants that the marketplace did not take, and why.</param>
    public Task SaveStockAsync(Guid shopId, string itemId, IReadOnlyDictionary<string, int> sent, IReadOnlyDictionary<string, string> refused, CancellationToken ct) => unitOfWork.InTransactionAsync<bool>($"marketplace:{shopId}", async () =>
    {
        foreach (var listing in (await marketplaces.GetListingsAsync(shopId, ct)).Where(l => l.ItemId == itemId && sent.ContainsKey(l.ModelId)))
        {
            if (refused.TryGetValue(listing.ModelId, out var why))
            {
                listing.Refuse(why, clock.GetUtcNow());
            }
            else
            {
                listing.Send(sent[listing.ModelId], clock.GetUtcNow());
            }
        }

        return true;
    }, ct);

    private Task ChangeAsync(Guid shopId, Action<MarketplaceShop> change, CancellationToken ct) => unitOfWork.InTransactionAsync<bool>($"marketplace:{shopId}", async () =>
    {
        if (await marketplaces.LockAsync(shopId, ct) is { RemovedAt: null } shop)
        {
            change(shop);
        }

        return true;
    }, ct);
}
