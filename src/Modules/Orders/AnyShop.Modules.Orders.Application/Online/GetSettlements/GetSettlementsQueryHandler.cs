using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.GetSettlements;

internal sealed class GetSettlementsQueryHandler(IReadDb db, IDeliveryCash cash, IActorNames actorNames, ICurrentAccess access)
    : IQueryHandler<GetSettlementsQuery, IReadOnlyList<SettlementResponse>>
{
    public async Task<Result<IReadOnlyList<SettlementResponse>>> HandleAsync(GetSettlementsQuery query, CancellationToken ct)
    {
        var settlements = await cash.GetSettlementsAsync(ct);
        if (access.Get().LocationIds is { } locationIds)
        {
            var ids = settlements.SelectMany(s => s.OrderIds).Distinct().ToList();
            var own = await db.Query<Order>().Where(o => ids.Contains(o.Id) && locationIds.Contains(o.LocationId)).Select(o => o.Id).ToHashSetAsync(ct);
            settlements = [.. settlements.Where(s => s.OrderIds.All(own.Contains))];
        }

        var names = await actorNames.LoadAsync([.. settlements.Select(s => s.Actor)], ct);
        return settlements.Select(s => new SettlementResponse(s.Id, s.OrderIds.Count, s.Expected, s.Received, s.Note, s.CreatedAt, names[s.Actor])).ToList();
    }
}
