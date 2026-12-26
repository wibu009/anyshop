using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Marketplaces;

namespace AnyShop.Modules.Orders.Application.Marketplaces;

/// <summary>Writes down what a marketplace said about the connection, the goods and the stock. Every step is one transaction.</summary>
internal sealed class MarketplaceDesk(IMarketplaceRepository marketplaces, MarketplaceAccounts accounts, ICatalog catalog, IUnitOfWork unitOfWork, TimeProvider clock)
{
    /// <returns>False if another round is at work.</returns>
    public async Task<bool> BeginAsync(Guid shopId, DateTimeOffset until, CancellationToken ct)
    {
        var began = false;
        await ChangeAsync(shopId, shop => began = shop.Begin(clock.GetUtcNow(), until), ct);
        return began;
    }

    /// <param name="until">Which round it is. If it took too long, another one may be at work already.</param>
    public Task EndAsync(Guid shopId, DateTimeOffset until, string? problem, bool isHeard, CancellationToken ct) => ChangeAsync(shopId, shop => shop.End(until, problem, isHeard ? clock.GetUtcNow() : null), ct);

    public Task RenewAsync(Guid shopId, MarketTokens tokens, CancellationToken ct) => ChangeAsync(shopId, shop => shop.Renew(accounts.Close(shopId, tokens), tokens.EndAt, clock.GetUtcNow()), ct);

    public Task DoubtTokensAsync(Guid shopId, CancellationToken ct) => ChangeAsync(shopId, shop => shop.DoubtTokens(), ct);

    public Task LockOutAsync(Guid shopId, CancellationToken ct) => ChangeAsync(shopId, shop => shop.LockOut(), ct);

    public Task KnowOrdersAsync(Guid shopId, DateTimeOffset until, CancellationToken ct) => ChangeAsync(shopId, shop => shop.KnowOrders(until), ct);

    public Task MarkTriedAsync(Guid shopId, IReadOnlyCollection<string> numbers, CancellationToken ct) => marketplaces.MarkTriedAsync(shopId, numbers, clock.GetUtcNow(), ct);

    public Task BeginListAsync(Guid shopId, CancellationToken ct) => ChangeAsync(shopId, shop => shop.BeginList(clock.GetUtcNow()), ct);

    public Task AskForListingsAsync(Guid shopId, CancellationToken ct) => ChangeAsync(shopId, shop => shop.AskForListings(), ct);

    /// <summary>One page of the list. After the last one, whatever was in none of them is gone.</summary>
    public Task SavePageAsync(Guid shopId, MarketPage<MarketListing> page, CancellationToken ct) => unitOfWork.InTransactionAsync<bool>($"marketplace:{shopId}", async () =>
    {
        // If somebody asked for a new list in the meantime, this page belongs to none.
        if (await marketplaces.LockAsync(shopId, ct) is not { RemovedAt: null, ListBeganAt: { } began } shop)
        {
            return false;
        }

        var now = clock.GetUtcNow();
        var unread = page.Unread ?? [];
        var known = (await marketplaces.GetListingsAsync(shopId, [.. page.Items.Select(i => i.ItemId).Concat(unread).Distinct()], ct)).ToDictionary(l => (l.ItemId, l.ModelId));
        // The SKU is what both shops have in common. Two variants never have the same one here.
        var variants = await catalog.FindBySkusAsync([.. page.Items.Select(f => f.Sku).OfType<string>().Distinct()], ct);
        foreach (var one in page.Items.DistinctBy(f => (f.ItemId, f.ModelId)))
        {
            if (!known.TryGetValue((one.ItemId, one.ModelId), out var listing))
            {
                marketplaces.Add(listing = MarketplaceListing.Create(shopId, one.ItemId, one.ModelId));
            }

            listing.Read(one.Title, one.Sku, one.Sku is not null && variants.TryGetValue(one.Sku, out var id) ? id : null, one.Stock, now);
        }

        foreach (var listing in known.Values.Where(l => unread.Contains(l.ItemId)))
        {
            listing.See(now);
        }

        shop.ReadPage(page.Next, now);
        if (shop.ListBeganAt is null)
        {
            await unitOfWork.SaveChangesAsync(ct);
            await marketplaces.ForgetListingsAsync(shopId, began, ct);
        }

        return true;
    }, ct);

    /// <param name="refused">The variants that the marketplace did not take, and why.</param>
    public Task SaveStockAsync(Guid shopId, string itemId, IReadOnlyDictionary<string, int> sent, IReadOnlyDictionary<string, string> refused, CancellationToken ct) => unitOfWork.InTransactionAsync<bool>($"marketplace:{shopId}", async () =>
    {
        foreach (var listing in (await marketplaces.GetListingsAsync(shopId, [itemId], ct)).Where(l => sent.ContainsKey(l.ModelId)))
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
