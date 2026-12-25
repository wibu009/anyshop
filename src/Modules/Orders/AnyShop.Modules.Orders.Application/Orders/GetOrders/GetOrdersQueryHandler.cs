using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrders;

internal sealed class GetOrdersQueryHandler(IReadDb db, IActorNames actorNames, ICurrentAccess access)
    : IQueryHandler<GetOrdersQuery, IReadOnlyList<OrderSummaryResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<OrderSummaryResponse>>> HandleAsync(GetOrdersQuery query, CancellationToken ct)
    {
        var locationIds = access.Get().LocationIds;
        var orders = db.Query<Order>().Where(o => locationIds == null || locationIds.Contains(o.LocationId));
        if (query.Before is { } lastId)
        {
            var lastTime = await db.Query<Order>().Where(o => o.Id == lastId)
                .Select(o => (DateTimeOffset?)o.CreatedAt).SingleOrDefaultAsync(ct);
            if (lastTime is null)
            {
                return OrderErrors.NotFound;
            }

            orders = orders.Where(o => o.CreatedAt < lastTime || (o.CreatedAt == lastTime && o.Id.CompareTo(lastId) < 0));
        }

        var page = await orders.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Take(PageSize).ToListAsync(ct);
        var names = await actorNames.LoadAsync(page.Select(o => o.Actor), ct);
        return page.ConvertAll(o => new OrderSummaryResponse(o.Id, o.Number, o.Channel.ToString(), o.Source?.ToString(), o.Status.ToString(), o.PaymentStatus.ToString(),
            o.FulfillmentStatus.ToString(), o.Currency, o.Total, o.CreatedAt, names[o.Actor]));
    }
}
