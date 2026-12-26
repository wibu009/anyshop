using System.Text.Json;
using AnyShop.Common.Application.Secrets;
using AnyShop.Modules.Orders.Domain.Marketplaces;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Marketplaces;

/// <summary>Opens the keys of a connected marketplace. Nothing else in the application sees them.</summary>
internal sealed class MarketplaceAccounts(IEnumerable<IMarketplace> marketplaces, ISecretBox secrets)
{
    public IEnumerable<IMarketplace> All => marketplaces;

    public IMarketplace? Find(string? provider) => marketplaces.SingleOrDefault(m => m.Info.Key == provider);

    /// <returns>Null if somebody disconnected it, or if the server has another key now.</returns>
    public MarketplaceApp? OpenApp(MarketplaceShop shop) => shop.RemovedAt is null && secrets.Open(PurposeOf(shop.Id), shop.AppSecret) is { } secret
        ? new MarketplaceApp(Enum.Parse<MarketplaceEnvironment>(shop.Environment), shop.AppId, shop.ServiceId, secret) : null;

    public MarketTokens? OpenTokens(MarketplaceShop shop) => shop.Tokens is not null && secrets.Open(PurposeOf(shop.Id), shop.Tokens) is { } text ? JsonSerializer.Deserialize<MarketTokens>(text) : null;

    public string Close(Guid shopId, MarketTokens tokens) => Close(shopId, JsonSerializer.Serialize(tokens));

    public string Close(Guid shopId, string secret) => secrets.Close(PurposeOf(shopId), secret);

    /// <summary>What an order from there says about where it came from.</summary>
    public static OrderSource SourceOf(string provider) => provider == MarketplaceKeys.TikTok ? OrderSource.TikTokShop : OrderSource.Shopee;

    /// <summary>A value that somebody moves to another connection cannot be opened there.</summary>
    private static string PurposeOf(Guid shopId) => $"marketplace:{shopId}";
}

internal static class MarketplaceWork
{
    /// <summary>In the outbox. The subject is the connection, so there is one conversation with it at a time.</summary>
    public const string Sync = "marketplace-sync";
}
