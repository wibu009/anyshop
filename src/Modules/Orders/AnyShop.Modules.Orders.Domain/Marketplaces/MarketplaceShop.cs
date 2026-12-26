using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Marketplaces;

/// <summary>The shop at a marketplace such as Shopee, with which this one shares its stock (rule 5.27).</summary>
public sealed class MarketplaceShop
{
    private MarketplaceShop()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Which marketplace, such as "shopee".</summary>
    public string Provider { get; private set; } = null!;
    public string Environment { get; private set; } = null!;

    /// <summary>The name of the marketplace, and the one of the shop there as soon as the owner has agreed.</summary>
    public string Name { get; private set; } = null!;

    /// <summary>The number of the app at the marketplace. It is not a secret.</summary>
    public string AppId { get; private set; } = null!;

    /// <summary>TikTok has another number for the page on which the owner agrees.</summary>
    public string? ServiceId { get; private set; }

    /// <summary>The key of the app, encrypted.</summary>
    public string AppSecret { get; private set; } = null!;

    /// <summary>What the marketplace gave to this server, encrypted. Empty until the owner has agreed there.</summary>
    public string? Tokens { get; private set; }

    /// <summary>What the marketplace calls the shop. It is not a secret, and says whether it is the same one after a new consent.</summary>
    public string? ShopNumber { get; private set; }

    /// <summary>If new tokens do not help against a refusal, the app misses a right.</summary>
    public DateTimeOffset? RenewedAt { get; private set; }

    /// <summary>The first of the two tokens ends then, and the second one brings a new pair.</summary>
    public DateTimeOffset? TokensEndAt { get; private set; }

    /// <summary>So many pieces of everything are never offered there, because two shops can sell the last one at the same moment.</summary>
    public decimal KeepBack { get; private set; }

    /// <summary>Orders that changed before this are known.</summary>
    public DateTimeOffset OrdersKnownUntil { get; private set; }

    /// <summary>Orders from before that were handled by hand.</summary>
    public DateTimeOffset OrdersSince { get; private set; }
    public DateTimeOffset? ListingsReadAt { get; private set; }

    /// <summary>When the list began that is being read, and its next page. A long one takes several rounds.</summary>
    public DateTimeOffset? ListBeganAt { get; private set; }
    public string? ListPage { get; private set; }

    /// <summary>Until then, a round is at work, and a second one would use the same tokens.</summary>
    public DateTimeOffset? BusyUntil { get; private set; }
    public DateTimeOffset? LastContactAt { get; private set; }

    /// <summary>Why it does not work at the moment.</summary>
    public string? Problem { get; private set; }

    /// <summary>The owner has to agree at the marketplace again.</summary>
    public bool NeedsConsent { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>It stays after that, because orders came from it. Only its secrets are gone.</summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    public static MarketplaceShop Prepare(Guid id, string provider, string name, string environment, string appId, string? serviceId, string appSecret, DateTimeOffset now) =>
        new() { Id = id, Provider = provider, Name = name, Environment = environment, AppId = appId, ServiceId = serviceId, AppSecret = appSecret, NeedsConsent = true, OrdersKnownUntil = now, OrdersSince = now, CreatedAt = now };

    /// <summary>The owner agreed at the marketplace.</summary>
    public void Open(string name, string shopNumber, string tokens, DateTimeOffset endAt) =>
        (Name, ShopNumber, Tokens, TokensEndAt, RenewedAt, NeedsConsent, Problem) = (name.Length <= 100 ? name : name[..100], shopNumber, tokens, endAt, null, false, null);

    /// <summary>The same shop was connected a moment ago, so what was bought in between belongs to this connection.</summary>
    public void GoOn(MarketplaceShop before) => (OrdersKnownUntil, OrdersSince, KeepBack) = (before.OrdersKnownUntil, before.OrdersSince, before.KeepBack);

    public void Renew(string tokens, DateTimeOffset endAt, DateTimeOffset now) => (Tokens, TokensEndAt, RenewedAt) = (tokens, endAt, now);

    /// <returns>False if another round is at work.</returns>
    public bool Begin(DateTimeOffset now, DateTimeOffset until)
    {
        if (BusyUntil > now)
        {
            return false;
        }

        BusyUntil = until;
        return true;
    }

    /// <param name="problem">What did not work. Empty if everything did.</param>
    /// <param name="heardAt">If the marketplace answered.</param>
    public void End(DateTimeOffset until, string? problem, DateTimeOffset? heardAt)
    {
        if (BusyUntil is { } mine && (mine - until).Duration() < TimeSpan.FromSeconds(1))
        {
            (BusyUntil, Problem, LastContactAt) = (null, problem is null ? null : Shorten(problem), heardAt ?? LastContactAt);
        }
    }

    /// <summary>The marketplace refused them before their time. They are renewed before the next request.</summary>
    public void DoubtTokens() => TokensEndAt = null;

    /// <summary>The marketplace does not accept this server any more.</summary>
    public void LockOut() => NeedsConsent = true;

    public void Keep(decimal back) => KeepBack = back;

    public void KnowOrders(DateTimeOffset until) => OrdersKnownUntil = until;

    /// <summary>The list is read again from its beginning, with the next round.</summary>
    public void AskForListings() => (ListingsReadAt, ListBeganAt, ListPage) = (null, null, null);

    public void BeginList(DateTimeOffset now) => ListBeganAt ??= now;

    /// <param name="next">Empty after the last page.</param>
    public void ReadPage(string? next, DateTimeOffset now) =>
        (ListPage, ListBeganAt, ListingsReadAt) = string.IsNullOrEmpty(next) ? (null, null, now) : (next, ListBeganAt, ListingsReadAt);

    public void Remove(DateTimeOffset now) => (AppSecret, Tokens, TokensEndAt, RemovedAt) = ("", null, null, now);

    private static string Shorten(string text) => text.Length <= 300 ? text : text[..300];
}

/// <summary>One thing that customers can choose at the marketplace, and what it is in this shop.</summary>
public sealed class MarketplaceListing
{
    private MarketplaceListing()
    {
    }

    public Guid Id { get; private set; }
    public Guid ShopId { get; private set; }

    /// <summary>The product at the marketplace.</summary>
    public string ItemId { get; private set; } = null!;

    /// <summary>The variant there. Shopee calls it "0" if there is only one.</summary>
    public string ModelId { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string? Sku { get; private set; }

    /// <summary>Empty if nobody knows yet what it is.</summary>
    public Guid? VariantId { get; private set; }

    /// <summary>A person chose it, so the SKU does not count any more.</summary>
    public bool IsChosen { get; private set; }

    /// <summary>The stock at the marketplace, as far as this shop knows: what it got last, or what its list said after that.</summary>
    public decimal? SentStock { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>Why the marketplace did not take the stock.</summary>
    public string? Problem { get; private set; }

    /// <summary>When it was in a list of the marketplace the last time.</summary>
    public DateTimeOffset SeenAt { get; private set; }

    /// <summary>It was not in the last list of the marketplace.</summary>
    public bool IsGone { get; private set; }

    /// <summary>It belonged to a variant that is not sold here any more, so nobody can buy it there either.</summary>
    public bool IsOver { get; private set; }

    public static MarketplaceListing Create(Guid shopId, string itemId, string modelId) => new() { Id = Guid.CreateVersion7(), ShopId = shopId, ItemId = itemId, ModelId = modelId };

    /// <param name="bySku">What has the same SKU in this shop.</param>
    /// <param name="stock">What the marketplace offers now. Somebody may have changed it there. Empty if it does not say.</param>
    public void Read(string title, string? sku, Guid? bySku, decimal? stock, DateTimeOffset now)
    {
        (Title, Sku, IsGone, SeenAt) = (title.Length <= 300 ? title : title[..300], sku, false, now);
        if (!IsChosen)
        {
            IsOver = bySku is null && (IsOver || VariantId is not null);
            Belong(bySku);
        }

        if (Problem is null)
        {
            SentStock = stock;
        }
    }

    public void Choose(Guid? variantId)
    {
        (IsChosen, IsOver) = (true, false);
        Belong(variantId);
    }

    /// <summary>It is still in the list, but the marketplace did not say more about it.</summary>
    public void See(DateTimeOffset now) => SeenAt = now;

    public void Send(decimal stock, DateTimeOffset now) => (SentStock, SentAt, Problem) = (stock, now, null);

    public void Refuse(string problem, DateTimeOffset now) => (SentStock, SentAt, Problem) = (null, now, problem.Length <= 300 ? problem : problem[..300]);

    private void Belong(Guid? variantId)
    {
        if (VariantId != variantId)
        {
            (VariantId, SentStock, Problem) = (variantId, null, null);
        }
    }
}

public enum MarketplaceOrderStatus
{
    /// <summary>It is not in this shop yet, and somebody has to help.</summary>
    Waiting,

    /// <summary>It is an order of this shop.</summary>
    Taken,

    /// <summary>Nothing happens any more.</summary>
    Closed,
}

/// <summary>An order at the marketplace, and the one that it became here. The details of the customer are only in the order.</summary>
public sealed class MarketplaceOrder
{
    private MarketplaceOrder()
    {
    }

    /// <summary>Also the ID of the order that it becomes, so it can never become two.</summary>
    public Guid Id { get; private set; }
    public Guid ShopId { get; private set; }

    /// <summary>What the marketplace calls it.</summary>
    public string Number { get; private set; } = null!;
    public MarketplaceOrderStatus Status { get; private set; }

    /// <summary>What a person has to know or do.</summary>
    public string? Problem { get; private set; }

    /// <summary>The last step did not work, so it is tried again until it does.</summary>
    public bool IsStuck { get; private set; }

    /// <summary>Everybody gets a turn, so a few orders that never work do not stop the others.</summary>
    public DateTimeOffset TriedAt { get; private set; }

    /// <summary>How many pieces of this shop are in it. Customers can take some back before it leaves.</summary>
    public int Pieces { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static MarketplaceOrder Create(Guid shopId, string number, DateTimeOffset now) => new() { Id = Guid.CreateVersion7(), ShopId = shopId, Number = number, TriedAt = now, CreatedAt = now };

    public void Take(int pieces) => (Status, Problem, Pieces) = (MarketplaceOrderStatus.Taken, null, pieces);

    /// <summary>Said once, and it stays until somebody has read it.</summary>
    public void Shrink(int pieces, string notice)
    {
        Pieces = pieces;
        Notice(notice);
    }

    public void Notice(string? problem) => (Problem, IsStuck) = (problem is { Length: > 300 } ? problem[..300] : problem, false);

    public void Fail(string problem)
    {
        Notice(problem);
        IsStuck = true;
    }

    /// <summary>The step that did not work before is done. What a person should read stays.</summary>
    public void Work()
    {
        if (IsStuck)
        {
            Notice(null);
        }
    }

    /// <param name="problem">Something that a person should still read.</param>
    public void Close(string? problem = null)
    {
        Status = MarketplaceOrderStatus.Closed;
        Notice(problem ?? (IsStuck ? null : Problem));
    }
}

public interface IMarketplaceRepository
{
    /// <summary>Locked until the transaction ends.</summary>
    Task<MarketplaceShop?> LockAsync(Guid id, CancellationToken ct);

    /// <summary>The shop that was connected before and is the same one there.</summary>
    Task<MarketplaceShop?> FindRemovedAsync(MarketplaceShop shop, CancellationToken ct);

    /// <summary>What is known about its goods belongs to the new connection now, and with it what it bought if that goes on.</summary>
    Task MoveAsync(Guid fromShopId, Guid toShopId, bool alsoOrders, CancellationToken ct);
    Task<IReadOnlyList<MarketplaceListing>> GetListingsAsync(Guid shopId, IReadOnlyCollection<string> itemIds, CancellationToken ct);

    /// <summary>What was not in the list that began then is not sold there any more.</summary>
    Task ForgetListingsAsync(Guid shopId, DateTimeOffset listBeganAt, CancellationToken ct);
    Task MarkTriedAsync(Guid shopId, IReadOnlyCollection<string> numbers, DateTimeOffset now, CancellationToken ct);
    Task<MarketplaceListing?> FindListingAsync(Guid id, CancellationToken ct);
    Task<MarketplaceOrder?> FindOrderAsync(Guid shopId, string number, CancellationToken ct);
    void Add(MarketplaceShop shop);
    void Add(MarketplaceListing listing);
    void Add(MarketplaceOrder order);
}
