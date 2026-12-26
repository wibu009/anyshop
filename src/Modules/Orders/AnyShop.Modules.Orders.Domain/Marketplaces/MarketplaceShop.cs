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

    /// <summary>The first of the two tokens ends then, and the second one brings a new pair.</summary>
    public DateTimeOffset? TokensEndAt { get; private set; }

    /// <summary>So many pieces of everything are never offered there, because two shops can sell the last one at the same moment.</summary>
    public decimal KeepBack { get; private set; }

    /// <summary>Orders that changed before this are known.</summary>
    public DateTimeOffset OrdersKnownUntil { get; private set; }
    public DateTimeOffset? ListingsReadAt { get; private set; }
    public DateTimeOffset? LastContactAt { get; private set; }

    /// <summary>Why it does not work at the moment.</summary>
    public string? Problem { get; private set; }

    /// <summary>The owner has to agree at the marketplace again.</summary>
    public bool NeedsConsent { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>It stays after that, because orders came from it. Only its secrets are gone.</summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    public static MarketplaceShop Prepare(Guid id, string provider, string name, string environment, string appId, string? serviceId, string appSecret, DateTimeOffset now) =>
        new() { Id = id, Provider = provider, Name = name, Environment = environment, AppId = appId, ServiceId = serviceId, AppSecret = appSecret, NeedsConsent = true, OrdersKnownUntil = now, CreatedAt = now };

    /// <summary>The owner agreed at the marketplace.</summary>
    public void Open(string name, string tokens, DateTimeOffset endAt) => (Name, Tokens, TokensEndAt, NeedsConsent, Problem) = (name.Length <= 100 ? name : name[..100], tokens, endAt, false, null);

    public void Renew(string tokens, DateTimeOffset endAt) => (Tokens, TokensEndAt, Problem) = (tokens, endAt, null);

    /// <summary>The marketplace refused them before their time. They are renewed before the next request.</summary>
    public void DoubtTokens() => TokensEndAt = null;

    /// <summary>The marketplace does not accept this server any more.</summary>
    public void LockOut(string problem) => (Problem, NeedsConsent) = (Shorten(problem), true);

    public void Keep(decimal back) => KeepBack = back;

    public void Hear(DateTimeOffset now) => (LastContactAt, Problem) = (now, null);

    public void Notice(string problem) => Problem = Shorten(problem);

    public void KnowOrders(DateTimeOffset until) => OrdersKnownUntil = until;

    public void ReadListings(DateTimeOffset? now) => ListingsReadAt = now;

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

    /// <summary>The stock that the marketplace got last.</summary>
    public decimal? SentStock { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>Why the marketplace did not take the stock.</summary>
    public string? Problem { get; private set; }

    /// <summary>It was not in the last list of the marketplace.</summary>
    public bool IsGone { get; private set; }

    public static MarketplaceListing Create(Guid shopId, string itemId, string modelId) => new() { Id = Guid.CreateVersion7(), ShopId = shopId, ItemId = itemId, ModelId = modelId };

    /// <param name="bySku">What has the same SKU in this shop.</param>
    public void Read(string title, string? sku, Guid? bySku)
    {
        (Title, Sku, IsGone) = (title.Length <= 300 ? title : title[..300], sku, false);
        if (!IsChosen)
        {
            Belong(bySku);
        }
    }

    public void Choose(Guid? variantId)
    {
        IsChosen = true;
        Belong(variantId);
    }

    public void Disappear() => IsGone = true;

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
    public DateTimeOffset CreatedAt { get; private set; }

    public static MarketplaceOrder Create(Guid shopId, string number, DateTimeOffset now) => new() { Id = Guid.CreateVersion7(), ShopId = shopId, Number = number, CreatedAt = now };

    public void Take() => (Status, Problem) = (MarketplaceOrderStatus.Taken, null);

    public void Notice(string? problem) => Problem = problem is { Length: > 300 } ? problem[..300] : problem;

    public void Close(string? problem = null)
    {
        Status = MarketplaceOrderStatus.Closed;
        Notice(problem);
    }
}

public interface IMarketplaceRepository
{
    /// <summary>Locked until the transaction ends.</summary>
    Task<MarketplaceShop?> LockAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<MarketplaceListing>> GetListingsAsync(Guid shopId, CancellationToken ct);
    Task<MarketplaceListing?> FindListingAsync(Guid id, CancellationToken ct);
    Task<MarketplaceOrder?> FindOrderAsync(Guid shopId, string number, CancellationToken ct);
    void Add(MarketplaceShop shop);
    void Add(MarketplaceListing listing);
    void Add(MarketplaceOrder order);
}
