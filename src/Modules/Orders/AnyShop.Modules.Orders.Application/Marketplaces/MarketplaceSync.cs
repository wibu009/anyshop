using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Outbox;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Marketplaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Orders.Application.Marketplaces;

/// <summary>
/// Talks to a marketplace again and again: it takes its orders, sends the stock and reads what is sold there. The marketplace is
/// always asked outside a transaction. Nothing depends on a single round, because the next one asks for everything again that
/// did not work.
/// </summary>
internal sealed partial class MarketplaceSync(
    IReadDb db, MarketplaceAccounts accounts, MarketplaceDesk desk, MarketplaceOrders orders, IAvailability availability, IUnitOfWork unitOfWork, TimeProvider clock, ILogger<MarketplaceSync> logger) : IOutboxHandler
{
    private static readonly TimeSpan BetweenRounds = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan AfterTrouble = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan AtOnce = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan BetweenLists = TimeSpan.FromHours(6);

    /// <summary>A round begins nothing new after that, so other work of the server gets its turn. The next one goes on.</summary>
    private static readonly TimeSpan RoundLasts = TimeSpan.FromMinutes(2);

    /// <summary>With the last request. If the server stops in the middle, the next round waits so long.</summary>
    private static readonly TimeSpan RoundAtMost = TimeSpan.FromMinutes(8);

    /// <summary>Tokens are renewed before they end, not when a request fails.</summary>
    private static readonly TimeSpan BeforeTheEnd = TimeSpan.FromMinutes(20);

    /// <summary>If a request is refused so soon after new tokens, others would not help either.</summary>
    private static readonly TimeSpan NewTokens = TimeSpan.FromMinutes(30);

    /// <summary>The clocks of both sides are not the same, and an order can show up a little late.</summary>
    private static readonly TimeSpan Overlap = TimeSpan.FromMinutes(10);

    /// <summary>After a long break, one day after the other, so every round gets something done.</summary>
    private static readonly TimeSpan LongestTime = TimeSpan.FromDays(1);

    /// <summary>What was refused is tried again after this time.</summary>
    private static readonly TimeSpan AfterRefusal = TimeSpan.FromHours(1);

    private const string NoAnswer = "The marketplace does not answer at the moment. The shop goes on trying.";
    private const string Unreadable = "The answer of the marketplace about it cannot be read.";

    /// <summary>Against a marketplace that never ends its list.</summary>
    private const int MostPages = 500;

    public string Kind => MarketplaceWork.Sync;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (await FindAsync(subjectId, ct) is not { } known)
        {
            return null;
        }

        if (known.NeedsConsent)
        {
            // Work goes on as soon as the owner has agreed, and until then nobody asks.
            return TimeSpan.FromHours(12);
        }

        var now = clock.GetUtcNow();
        var until = now + RoundAtMost;
        if (!await desk.BeginAsync(subjectId, until, ct))
        {
            // Somebody woke this up while a round is at work.
            return TimeSpan.FromSeconds(10);
        }

        // What the last round changed counts, above all its tokens.
        var round = new Round((await FindAsync(subjectId, ct))!, now + RoundLasts);
        try
        {
            await WorkAsync(round, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // The outbox would wait longer and longer.
            LogFailed(e, subjectId);
            unitOfWork.Forget();
            round.Say("Something went wrong on this server. It goes on trying, and its log says more.");
            round.Pause = AfterTrouble;
        }
        finally
        {
            await desk.EndAsync(subjectId, until, round.Problem, round.IsHeard, CancellationToken.None);
        }

        return round.Pause;
    }

    private async Task<MarketplaceShop?> FindAsync(Guid id, CancellationToken ct) => await db.Query<MarketplaceShop>().SingleOrDefaultAsync(s => s.Id == id && s.RemovedAt == null, ct);

    private async Task WorkAsync(Round round, CancellationToken ct)
    {
        var shop = round.Shop;
        if (accounts.Find(shop.Provider) is not { } marketplace || accounts.OpenApp(shop) is not { } app || accounts.OpenTokens(shop) is not { } tokens)
        {
            round.Say("The server cannot read the key of this marketplace any more. Disconnect it and connect it again.");
            round.Pause = TimeSpan.FromMinutes(30);
            return;
        }

        if (!(shop.TokensEndAt > clock.GetUtcNow() + BeforeTheEnd))
        {
            var renewed = await marketplace.RenewAsync(app, tokens, ct);
            if (renewed.Value is null)
            {
                round.Say(renewed.Refusal ?? NoAnswer);
                round.Pause = AfterTrouble;
                if (renewed.IsLockedOut)
                {
                    await desk.LockOutAsync(shop.Id, ct);
                }

                return;
            }

            tokens = renewed.Value;
            await desk.RenewAsync(shop.Id, tokens, ct);
            round.HasNewTokens = true;
        }

        var account = new MarketplaceAccount(app, tokens);
        // Orders first, because customers wait for them. A long list of goods must not stop them or the stock.
        _ = await TakeOrdersAsync(round, marketplace, account, ct) && await SendStockAsync(round, marketplace, account, ct)
            && await ReadListingsAsync(round, marketplace, account, ct) && await SendStockAsync(round, marketplace, account, ct);
    }

    /// <returns>False if nothing else works now either.</returns>
    private async Task<bool> TakeOrdersAsync(Round round, IMarketplace marketplace, MarketplaceAccount account, CancellationToken ct)
    {
        var (shop, now) = (round.Shop, clock.GetUtcNow());
        var from = shop.OrdersKnownUntil - Overlap;
        var until = from + LongestTime < now ? from + LongestTime : now;
        var changed = new List<string>();
        string? next = null;
        for (var i = 0; i < MostPages; i++)
        {
            var page = await marketplace.GetChangedOrdersAsync(account, from, until, next, ct);
            if (page.Value is null)
            {
                return await GoesOnAsync(round, page, ct);
            }

            changed.AddRange(page.Value.Items);
            next = page.Value.Next;
            if (string.IsNullOrEmpty(next))
            {
                break;
            }
        }

        round.IsHeard = true;
        // What waits may work now, because somebody received goods or said what a listing is. Whoever waited longest is next.
        var waiting = await db.Query<MarketplaceOrder>().Where(o => o.ShopId == shop.Id && (o.Status == MarketplaceOrderStatus.Waiting || (o.Status == MarketplaceOrderStatus.Taken && o.IsStuck)))
            .OrderBy(o => o.TriedAt).ThenBy(o => o.Id).Select(o => o.Number).Take(IMarketplace.MostOrders).ToListAsync(ct);
        await desk.MarkTriedAsync(shop.Id, waiting, ct);
        foreach (var numbers in changed.Union(waiting).Chunk(IMarketplace.MostOrders))
        {
            if (round.IsOver(clock.GetUtcNow()))
            {
                round.Pause = AtOnce;
                return true;
            }

            var found = await AskAsync(marketplace, account, numbers, ct);
            if (found.Value is null && (found.Refusal is null || found.IsLockedOut))
            {
                return await GoesOnAsync(round, found, ct);
            }

            // One order that nobody can read must not hide the others.
            var all = found.Value?.ToList() ?? [];
            foreach (var number in found.Value is null ? numbers : [])
            {
                var one = await AskAsync(marketplace, account, [number], ct);
                if (one.Value is not null)
                {
                    all.AddRange(one.Value);
                }
                else if (one.Refusal is { } why)
                {
                    await orders.FailAsync(shop, number, why, ct);
                }
            }

            // The oldest one gets the last piece.
            foreach (var order in all.OrderBy(o => o.CreatedAt))
            {
                await orders.HearAsync(shop, order, ct);
            }
        }

        await desk.KnowOrdersAsync(shop.Id, until, ct);
        if (until < now)
        {
            round.Pause = AtOnce;
        }

        return true;
    }

    private async Task<MarketAnswer<IReadOnlyList<MarketOrder>>> AskAsync(IMarketplace marketplace, MarketplaceAccount account, IReadOnlyCollection<string> numbers, CancellationToken ct)
    {
        try
        {
            return await marketplace.GetOrdersAsync(account, numbers, ct);
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or OverflowException or ArgumentException)
        {
            LogUnreadable(e, marketplace.Info.Name);
            return MarketAnswer<IReadOnlyList<MarketOrder>>.Refused(Unreadable);
        }
    }

    /// <returns>False if nothing else works now either.</returns>
    private async Task<bool> SendStockAsync(Round round, IMarketplace marketplace, MarketplaceAccount account, CancellationToken ct)
    {
        var shop = round.Shop;
        var listings = await db.Query<MarketplaceListing>().Where(l => l.ShopId == shop.Id && (l.VariantId != null || l.IsOver) && !l.IsGone).ToListAsync(ct);
        if (listings.Count == 0)
        {
            return true;
        }

        var available = await availability.GetAsync([.. listings.Select(l => l.VariantId).OfType<Guid>().Distinct()], ct);
        int StockOf(MarketplaceListing l) => l.VariantId is { } id ? (int)Math.Clamp(Math.Floor(available.GetValueOrDefault(id) - shop.KeepBack), 0, 99_999) : 0;
        foreach (var item in listings.Where(l => l.SentStock != StockOf(l) && (l.Problem is null || l.SentAt is null || l.SentAt < clock.GetUtcNow() - AfterRefusal)).GroupBy(l => l.ItemId))
        {
            if (round.IsOver(clock.GetUtcNow()))
            {
                round.Pause = AtOnce;
                return true;
            }

            var stock = item.ToDictionary(l => l.ModelId, StockOf);
            var answer = await marketplace.SendStockAsync(account, item.Key, stock, ct);
            if (answer.Value is null && (answer.Refusal is null || answer.IsLockedOut))
            {
                return await GoesOnAsync(round, answer, ct);
            }

            // One product that the marketplace does not like must not stop all others.
            await desk.SaveStockAsync(shop.Id, item.Key, stock, answer.Value ?? stock.Keys.ToDictionary(k => k, _ => answer.Refusal!), ct);
        }

        return true;
    }

    /// <summary>Page by page, because a big shop needs longer than one round.</summary>
    /// <returns>False if there is nothing new to send stock for.</returns>
    private async Task<bool> ReadListingsAsync(Round round, IMarketplace marketplace, MarketplaceAccount account, CancellationToken ct)
    {
        var shop = round.Shop;
        if (shop.ListBeganAt is null && shop.ListingsReadAt > clock.GetUtcNow() - BetweenLists)
        {
            return false;
        }

        await desk.BeginListAsync(shop.Id, ct);
        var next = shop.ListPage;
        do
        {
            if (round.IsOver(clock.GetUtcNow()))
            {
                round.Pause = AtOnce;
                return true;
            }

            var page = await marketplace.GetListingsAsync(account, next, ct);
            if (page.Value is null)
            {
                if (page.Refusal is not null && next is not null)
                {
                    // The marketplace may have forgotten this page, so the list begins again.
                    await desk.AskForListingsAsync(shop.Id, ct);
                }

                return await GoesOnAsync(round, page, ct);
            }

            round.IsHeard = true;
            await desk.SavePageAsync(shop.Id, page.Value, ct);
            next = page.Value.Next;
        }
        while (!string.IsNullOrEmpty(next));
        return true;
    }

    /// <summary>What a missing answer means for the rest of the round.</summary>
    /// <returns>False if nothing else works now either.</returns>
    private async Task<bool> GoesOnAsync<T>(Round round, MarketAnswer<T> answer, CancellationToken ct)
        where T : class
    {
        if (answer.IsLockedOut && !round.HasNewTokens && !(round.Shop.RenewedAt > clock.GetUtcNow() - NewTokens))
        {
            // The token may be over earlier than it said. The next round gets a new one.
            await desk.DoubtTokensAsync(round.Shop.Id, ct);
            round.Pause = TimeSpan.FromSeconds(5);
            return false;
        }

        round.Say(answer.Refusal ?? NoAnswer);
        if (answer.Refusal is not null && !answer.IsLockedOut)
        {
            return true;
        }

        // New tokens did not help, so the app may miss a right for this and still have the others.
        round.Pause = AfterTrouble;
        return answer.IsLockedOut;
    }

    [LoggerMessage(LogLevel.Error, "The work with the marketplace {ShopId} failed and goes on in a few minutes")]
    private partial void LogFailed(Exception e, Guid shopId);

    [LoggerMessage(LogLevel.Warning, "An order at {Marketplace} cannot be read")]
    private partial void LogUnreadable(Exception e, string marketplace);

    private sealed class Round(MarketplaceShop shop, DateTimeOffset end)
    {
        public MarketplaceShop Shop => shop;
        public bool HasNewTokens { get; set; }
        public bool IsHeard { get; set; }

        /// <summary>The first thing that did not work is usually the reason for the others.</summary>
        public string? Problem { get; private set; }
        public TimeSpan Pause { get; set; } = BetweenRounds;

        public bool IsOver(DateTimeOffset now) => now >= end;

        public void Say(string problem) => Problem ??= problem;
    }
}
