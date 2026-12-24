using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.GetGoesWith;

internal sealed class GetGoesWithQueryHandler(IReadDb db, IWebShop shop, TimeProvider clock) : IQueryHandler<GetGoesWithQuery, IReadOnlyList<Guid>>
{
    private const int MostGiven = 20;
    private const int MostOrders = 2000;
    private const int MostFound = 12;

    /// <summary>What one or two customers bought is their business, and says nothing about others.</summary>
    private const int FewestOrders = 3;
    private static readonly TimeSpan Since = TimeSpan.FromDays(180);

    public async Task<Result<IReadOnlyList<Guid>>> HandleAsync(GetGoesWithQuery query, CancellationToken ct)
    {
        if (!await shop.IsVisibleAsync(ct))
        {
            return WebShopErrors.Closed;
        }

        var (given, since) = (query.VariantIds.Take(MostGiven).ToList(), clock.GetUtcNow() - Since);
        var orders = db.Query<Order>().Where(o => o.CreatedAt >= since && o.Status != OrderStatus.Cancelled && o.Lines.Any(l => given.Contains(l.VariantId)))
            .OrderByDescending(o => o.CreatedAt).Take(MostOrders);
        return await orders.SelectMany(o => o.Lines, (o, l) => new { o.Id, l.VariantId }).Where(x => !given.Contains(x.VariantId)).Distinct()
            .GroupBy(x => x.VariantId).Where(g => g.Count() >= FewestOrders).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Take(MostFound).Select(g => g.Key).ToListAsync(ct);
    }
}
