using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Marketplaces;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Marketplaces;

[Requires(Permission.ManageProducts, Permission.ManageOnlineOrders)]
public sealed record GetMarketplacesQuery : IQuery<MarketplacesResponse>;

/// <param name="CanKeepSecrets">False if the server has no key for secrets.</param>
/// <param name="Known">What this shop can be connected to.</param>
public sealed record MarketplacesResponse(bool CanKeepSecrets, IReadOnlyList<MarketplaceEnvironment> Environments, IReadOnlyList<MarketplaceInfo> Known, IReadOnlyList<ConnectedMarketplace> Connected);

/// <param name="NeedsConsent">The owner has to agree at the marketplace, for the first time or again.</param>
/// <param name="IsOpen">It worked at least once.</param>
/// <param name="ToHelp">Orders that cannot become orders of this shop without a person, and those with a notice.</param>
public sealed record ConnectedMarketplace(
    Guid Id, string Provider, string Name, string Environment, decimal KeepBack, bool NeedsConsent, bool IsOpen, string? Problem, DateTimeOffset? LastContactAt, int Listings, int Unlinked, int Refused, IReadOnlyList<OrderToHelp> ToHelp);

/// <param name="OrderId">Empty while it is not an order of this shop.</param>
/// <param name="IsStuck">It is tried again by itself. Otherwise it is something to read.</param>
public sealed record OrderToHelp(string Number, string Problem, Guid? OrderId, bool IsStuck, DateTimeOffset CreatedAt);

/// <param name="Show">"unlinked", "refused", or empty for everything.</param>
[Requires(Permission.ManageProducts, Permission.ManageOnlineOrders)]
public sealed record GetMarketplaceListingsQuery(Guid ShopId, string? Show, string? Search) : IQuery<IReadOnlyList<ListingResponse>>;

/// <param name="IsChosen">A person said it. Otherwise it has the same SKU.</param>
/// <param name="SentStock">What the marketplace got last.</param>
public sealed record ListingResponse(Guid Id, string Title, string? Sku, Guid? VariantId, bool IsChosen, decimal? SentStock, DateTimeOffset? SentAt, string? Problem);

internal sealed class GetMarketplacesQueryHandler(IReadDb db, MarketplaceAccounts accounts, MarketplaceRules rules, ISecretBox secrets) : IQueryHandler<GetMarketplacesQuery, MarketplacesResponse>
{
    private const int MostToHelp = 50;

    public async Task<Result<MarketplacesResponse>> HandleAsync(GetMarketplacesQuery query, CancellationToken ct)
    {
        var connected = new List<ConnectedMarketplace>();
        foreach (var shop in await db.Query<MarketplaceShop>().Where(s => s.RemovedAt == null).OrderBy(s => s.CreatedAt).ToListAsync(ct))
        {
            var listings = db.Query<MarketplaceListing>().Where(l => l.ShopId == shop.Id && !l.IsGone);
            var toHelp = await db.Query<MarketplaceOrder>().Where(o => o.ShopId == shop.Id && o.Problem != null && !db.Query<Order>().Any(x => x.Id == o.Id && x.Status == OrderStatus.Cancelled && o.Status == MarketplaceOrderStatus.Taken))
                .OrderByDescending(o => o.CreatedAt).Take(MostToHelp).Select(o => new OrderToHelp(o.Number, o.Problem!, o.Status == MarketplaceOrderStatus.Waiting ? null : o.Id, o.IsStuck, o.CreatedAt)).ToListAsync(ct);
            connected.Add(new ConnectedMarketplace(shop.Id, shop.Provider, shop.Name, shop.Environment, shop.KeepBack, shop.NeedsConsent, shop.Tokens is not null, shop.Problem, shop.LastContactAt,
                await listings.CountAsync(ct), await listings.CountAsync(l => l.VariantId == null && !l.IsChosen, ct), await listings.CountAsync(l => l.Problem != null, ct), toHelp));
        }

        return new MarketplacesResponse(secrets.IsReady, rules.Environments, [.. accounts.All.Select(m => m.Info)], connected);
    }
}

internal sealed class GetMarketplaceListingsQueryHandler(IReadDb db) : IQueryHandler<GetMarketplaceListingsQuery, IReadOnlyList<ListingResponse>>
{
    private const int Most = 200;

    public async Task<Result<IReadOnlyList<ListingResponse>>> HandleAsync(GetMarketplaceListingsQuery query, CancellationToken ct)
    {
        var listings = db.Query<MarketplaceListing>().Where(l => l.ShopId == query.ShopId && !l.IsGone);
        listings = query.Show switch
        {
            "unlinked" => listings.Where(l => l.VariantId == null && !l.IsChosen),
            "refused" => listings.Where(l => l.Problem != null),
            _ => listings,
        };
        foreach (var word in (query.Search ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(5))
        {
            listings = listings.Where(l => l.Title.ToLower().Contains(word) || l.Sku!.ToLower().Contains(word));
        }

        return await listings.OrderBy(l => l.Title).ThenBy(l => l.Id).Take(Most).Select(l => new ListingResponse(l.Id, l.Title, l.Sku, l.VariantId, l.IsChosen, l.SentStock, l.SentAt, l.Problem)).ToListAsync(ct);
    }
}
