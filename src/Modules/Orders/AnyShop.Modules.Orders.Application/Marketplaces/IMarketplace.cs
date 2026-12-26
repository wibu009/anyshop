namespace AnyShop.Modules.Orders.Application.Marketplaces;

/// <summary>
/// The contract of a marketplace. It only translates: it knows how to talk to one company, and nothing about this shop or the
/// database.
/// </summary>
public interface IMarketplace
{
    MarketplaceInfo Info { get; }

    /// <summary>The page on which the owner agrees that this server works with their shop.</summary>
    Uri GetConsentPage(MarketplaceApp app, Uri back, string state);

    /// <summary>The first tokens, with the code that the marketplace gave to the owner.</summary>
    /// <param name="shopNumber">The marketplace says it next to the code, or empty.</param>
    Task<MarketAnswer<MarketGrant>> OpenAsync(MarketplaceApp app, string code, string? shopNumber, CancellationToken ct);

    /// <summary>A new pair of tokens. The old ones may stop working at once.</summary>
    Task<MarketAnswer<MarketTokens>> RenewAsync(MarketplaceApp app, MarketTokens tokens, CancellationToken ct);

    /// <summary>What customers can buy there.</summary>
    /// <param name="page">Empty for the first one.</param>
    Task<MarketAnswer<MarketPage<MarketListing>>> GetListingsAsync(MarketplaceAccount account, string? page, CancellationToken ct);

    /// <summary>Sets how many customers can buy of the variants of one product.</summary>
    /// <returns>Which variants were refused, and why.</returns>
    Task<MarketAnswer<IReadOnlyDictionary<string, string>>> SendStockAsync(MarketplaceAccount account, string itemId, IReadOnlyDictionary<string, int> stock, CancellationToken ct);

    /// <summary>The numbers of the orders that changed in this time, which is at most two weeks long.</summary>
    Task<MarketAnswer<MarketPage<string>>> GetChangedOrdersAsync(MarketplaceAccount account, DateTimeOffset from, DateTimeOffset until, string? page, CancellationToken ct);

    /// <param name="numbers">At most <see cref="MostOrders"/>.</param>
    Task<MarketAnswer<IReadOnlyList<MarketOrder>>> GetOrdersAsync(MarketplaceAccount account, IReadOnlyCollection<string> numbers, CancellationToken ct);

    /// <summary>So many orders in one question.</summary>
    const int MostOrders = 50;
}

/// <param name="Key">Never changes, because connections refer to it.</param>
/// <param name="AppHelp">Where the owner finds the number and the key of the app.</param>
/// <param name="ServiceHelp">Null if there is no other number for the page of consent.</param>
public sealed record MarketplaceInfo(string Key, string Name, string AppHelp, string? ServiceHelp);

/// <summary>They are saved with every connection, so they never change.</summary>
public static class MarketplaceKeys
{
    public const string Shopee = "shopee";
    public const string TikTok = "tiktok-shop";
}

public enum MarketplaceEnvironment
{
    /// <summary>A simulator on the developer's own computer. Only in Development.</summary>
    Practice,

    /// <summary>The test system of the marketplace. Nobody buys anything.</summary>
    Sandbox,
    Live,
}

/// <summary>The app of the shop, with a readable key. Never save, log or return it.</summary>
public sealed record MarketplaceApp(MarketplaceEnvironment Environment, string Id, string? ServiceId, string Secret)
{
    // A record would print its values.
    public override string ToString() => $"Marketplace app ({Environment})";
}

/// <param name="Renewal">Brings the next pair, once.</param>
/// <param name="ShopNumber">The shop at the marketplace, as its requests need it.</param>
public sealed record MarketTokens(string Access, string Renewal, string ShopNumber, DateTimeOffset EndAt)
{
    public override string ToString() => "Marketplace tokens";
}

public sealed record MarketplaceAccount(MarketplaceApp App, MarketTokens Tokens);

/// <param name="ShopNumber">Always the same for one shop, unlike what its requests may need.</param>
/// <param name="ShopName">What customers see there.</param>
public sealed record MarketGrant(MarketTokens Tokens, string ShopNumber, string ShopName);

/// <summary>What a marketplace said. Without a value and without a refusal, there was no answer.</summary>
/// <param name="Refusal">Why it does not do it, in its own words.</param>
/// <param name="IsLockedOut">It does not accept this server any more. New tokens may help, or the owner has to agree again.</param>
public sealed record MarketAnswer<T>(T? Value, string? Refusal, bool IsLockedOut = false)
    where T : class
{
    public static MarketAnswer<T> None { get; } = new(null, null);

    public static MarketAnswer<T> Refused(string? why, bool isLockedOut = false) =>
        new(null, string.IsNullOrWhiteSpace(why) ? "The marketplace refused it and gave no reason." : why.Length <= 250 ? why : $"{why[..249]}…", isLockedOut);

    public MarketAnswer<TOther> As<TOther>()
        where TOther : class => new(null, Refusal, IsLockedOut);

    public static implicit operator MarketAnswer<T>(T value) => new(value, null);
}

/// <param name="Next">Empty on the last page.</param>
/// <param name="Unread">Products that are there, but about which the marketplace did not say more.</param>
public sealed record MarketPage<T>(IReadOnlyList<T> Items, string? Next, IReadOnlyCollection<string>? Unread = null);

/// <param name="Stock">What the marketplace offers now. Empty if it does not say.</param>
public sealed record MarketListing(string ItemId, string ModelId, string Title, string? Sku, int? Stock);

public enum MarketStage
{
    /// <summary>The marketplace still waits for the money, or for something else. It is not an order yet.</summary>
    NotYet,

    /// <summary>The shop should pack it.</summary>
    ToSend,

    /// <summary>The carrier has it.</summary>
    OnTheWay,

    /// <summary>The customer has it and cannot send it back any more.</summary>
    Done,
    Cancelled,

    /// <summary>The customer wants to give it back.</summary>
    ComesBack,
}

/// <param name="Currency">Refused if it is not the one of this shop.</param>
/// <param name="Phone">Marketplaces often hide a part of it.</param>
/// <param name="Reason">Why it was cancelled.</param>
/// <param name="WasSent">The carrier had the goods, whatever happened after that.</param>
/// <param name="Unclear">Why nobody can know now what it costs.</param>
public sealed record MarketOrder(
    string Number, MarketStage Stage, DateTimeOffset CreatedAt, string Currency, IReadOnlyList<MarketLine> Lines, string? BuyerName, string? Phone, string? Address, string? Note, string? TrackingCode, string? Reason,
    bool WasSent = false, string? Unclear = null);

/// <param name="Price">Of one piece, after what the shop itself takes off. What the marketplace takes off is its own matter.</param>
/// <param name="Total">Of all pieces, if one piece has no round price because they were sold together.</param>
public sealed record MarketLine(string ItemId, string ModelId, string? Sku, string Title, int Quantity, decimal Price, decimal? Total = null);

/// <param name="HasSimulator">Only in Development. Elsewhere, nobody can choose the practice system.</param>
public sealed record MarketplaceRules(bool HasSimulator)
{
    public IReadOnlyList<MarketplaceEnvironment> Environments => [.. Enum.GetValues<MarketplaceEnvironment>().Where(e => HasSimulator || e != MarketplaceEnvironment.Practice)];
}
