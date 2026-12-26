using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Outbox;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Marketplaces;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Marketplaces;

/// <summary>
/// Talks to a marketplace again and again: it reads what is sold there, takes its orders and sends the stock. The marketplace is
/// always asked outside a transaction. Nothing depends on a single round, because the next one asks for everything again that
/// did not work.
/// </summary>
internal sealed class MarketplaceSync(IReadDb db, MarketplaceAccounts accounts, MarketplaceDesk desk, MarketplaceOrders orders, IAvailability availability, TimeProvider clock) : IOutboxHandler
{
    private static readonly TimeSpan BetweenRounds = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan AfterTrouble = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan BetweenLists = TimeSpan.FromHours(6);

    /// <summary>Tokens are renewed before they end, not when a request fails.</summary>
    private static readonly TimeSpan BeforeTheEnd = TimeSpan.FromMinutes(20);

    /// <summary>The clocks of both sides are not the same, and an order can show up a little late.</summary>
    private static readonly TimeSpan Overlap = TimeSpan.FromMinutes(10);

    /// <summary>Marketplaces answer for at most two weeks at once.</summary>
    private static readonly TimeSpan LongestTime = TimeSpan.FromDays(14);

    /// <summary>What was refused is tried again after this time.</summary>
    private static readonly TimeSpan AfterRefusal = TimeSpan.FromHours(1);

    private const string NoAnswer = "The marketplace does not answer at the moment. The shop goes on trying.";

    /// <summary>Against a marketplace that never ends its list.</summary>
    private const int MostPages = 500;

    public string Kind => MarketplaceWork.Sync;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (await db.Query<MarketplaceShop>().SingleOrDefaultAsync(s => s.Id == subjectId, ct) is not { RemovedAt: null } shop || accounts.Find(shop.Provider) is not { } marketplace)
        {
            return null;
        }

        if (shop.NeedsConsent)
        {
            // Work goes on as soon as the owner has agreed, and until then nobody asks.
            return TimeSpan.FromHours(12);
        }

        if (accounts.OpenApp(shop) is not { } app || accounts.OpenTokens(shop) is not { } tokens)
        {
            await desk.NoticeAsync(shop.Id, "The server cannot read the key of this marketplace any more. Disconnect it and connect it again.", isLockedOut: false, ct);
            return TimeSpan.FromMinutes(30);
        }

        if (!(shop.TokensEndAt > clock.GetUtcNow() + BeforeTheEnd))
        {
            var renewed = await marketplace.RenewAsync(app, tokens, ct);
            if (renewed.Value is null)
            {
                await desk.NoticeAsync(shop.Id, renewed.Refusal ?? NoAnswer, renewed.IsLockedOut, ct);
                return AfterTrouble;
            }

            tokens = renewed.Value;
            await desk.RenewAsync(shop.Id, tokens, ct);
        }

        var account = new MarketplaceAccount(app, tokens);
        return await ReadListingsAsync(shop, marketplace, account, ct) ?? await TakeOrdersAsync(shop, marketplace, account, ct) ?? await SendStockAsync(shop, marketplace, account, ct) ?? BetweenRounds;
    }

    /// <returns>How long to wait if it did not work.</returns>
    private async Task<TimeSpan?> ReadListingsAsync(MarketplaceShop shop, IMarketplace marketplace, MarketplaceAccount account, CancellationToken ct)
    {
        if (shop.ListingsReadAt > clock.GetUtcNow() - BetweenLists)
        {
            return null;
        }

        var all = await ReadAllAsync(page => marketplace.GetListingsAsync(account, page, ct));
        if (all.Value is null)
        {
            return await FailAsync(shop, all, ct);
        }

        await desk.SaveListingsAsync(shop.Id, all.Value, ct);
        return null;
    }

    private async Task<TimeSpan?> TakeOrdersAsync(MarketplaceShop shop, IMarketplace marketplace, MarketplaceAccount account, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var from = shop.OrdersKnownUntil - Overlap;
        var until = from + LongestTime < now ? from + LongestTime : now;
        var changed = await ReadAllAsync(page => marketplace.GetChangedOrdersAsync(account, from, until, page, ct));
        if (changed.Value is null)
        {
            return await FailAsync(shop, changed, ct);
        }

        // What waits for help may work now, because somebody received goods or said what a listing is.
        var waiting = await db.Query<MarketplaceOrder>().Where(o => o.ShopId == shop.Id && o.Status == MarketplaceOrderStatus.Waiting).OrderBy(o => o.Id).Select(o => o.Number).Take(IMarketplace.MostOrders).ToListAsync(ct);
        foreach (var numbers in changed.Value.Union(waiting).Chunk(IMarketplace.MostOrders))
        {
            var found = await marketplace.GetOrdersAsync(account, numbers, ct);
            if (found.Value is null)
            {
                return await FailAsync(shop, found, ct);
            }

            // The oldest one gets the last piece.
            foreach (var order in found.Value.OrderBy(o => o.CreatedAt))
            {
                await orders.HearAsync(shop, order, ct);
            }
        }

        await desk.KnowOrdersAsync(shop.Id, until, ct);
        // After a long break, the rest comes at once.
        return until < now ? TimeSpan.FromSeconds(1) : null;
    }

    private async Task<TimeSpan?> SendStockAsync(MarketplaceShop shop, IMarketplace marketplace, MarketplaceAccount account, CancellationToken ct)
    {
        var listings = await db.Query<MarketplaceListing>().Where(l => l.ShopId == shop.Id && l.VariantId != null && !l.IsGone).ToListAsync(ct);
        if (listings.Count == 0)
        {
            return null;
        }

        var available = await availability.GetAsync([.. listings.Select(l => l.VariantId!.Value).Distinct()], ct);
        int StockOf(MarketplaceListing l) => (int)Math.Clamp(Math.Floor(available.GetValueOrDefault(l.VariantId!.Value) - shop.KeepBack), 0, 99_999);
        foreach (var item in listings.Where(l => l.SentStock != StockOf(l) && (l.Problem is null || l.SentAt is null || l.SentAt < clock.GetUtcNow() - AfterRefusal)).GroupBy(l => l.ItemId))
        {
            var stock = item.ToDictionary(l => l.ModelId, StockOf);
            var answer = await marketplace.SendStockAsync(account, item.Key, stock, ct);
            if (answer.Value is null && (answer.Refusal is null || answer.IsLockedOut))
            {
                return await FailAsync(shop, answer, ct);
            }

            // One product that the marketplace does not like must not stop all others.
            await desk.SaveStockAsync(shop.Id, item.Key, stock, answer.Value ?? stock.Keys.ToDictionary(k => k, _ => answer.Refusal!), ct);
        }

        return null;
    }

    private static async Task<MarketAnswer<IReadOnlyList<T>>> ReadAllAsync<T>(Func<string?, Task<MarketAnswer<MarketPage<T>>>> read)
    {
        var all = new List<T>();
        string? next = null;
        for (var i = 0; i < MostPages; i++)
        {
            var page = await read(next);
            if (page.Value is null)
            {
                return page.As<IReadOnlyList<T>>();
            }

            all.AddRange(page.Value.Items);
            next = page.Value.Next;
            if (string.IsNullOrEmpty(next))
            {
                break;
            }
        }

        return new MarketAnswer<IReadOnlyList<T>>(all, null);
    }

    private async Task<TimeSpan?> FailAsync<T>(MarketplaceShop shop, MarketAnswer<T> answer, CancellationToken ct)
        where T : class
    {
        if (answer.IsLockedOut)
        {
            // The token may be over earlier than it said. The next round gets a new one, and only if that is refused does the owner have to agree again.
            await desk.DoubtTokensAsync(shop.Id, ct);
            return TimeSpan.FromSeconds(5);
        }

        await desk.NoticeAsync(shop.Id, answer.Refusal ?? NoAnswer, isLockedOut: false, ct);
        return AfterTrouble;
    }
}
