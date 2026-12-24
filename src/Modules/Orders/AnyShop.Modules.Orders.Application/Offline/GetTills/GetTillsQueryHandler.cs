using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Offline;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Offline.GetTills;

internal sealed class GetTillsQueryHandler(IReadDb db, IActorNames actorNames) : IQueryHandler<GetTillsQuery, IReadOnlyList<TillResponse>>
{
    public async Task<Result<IReadOnlyList<TillResponse>>> HandleAsync(GetTillsQuery query, CancellationToken ct)
    {
        var tills = await db.Query<OfflineTill>().OrderByDescending(t => t.Number).Take(200).Select(t => new
        {
            Till = t, LastSaleAt = db.Query<OfflineSale>().Where(s => s.TillId == t.Id).Max(s => (DateTimeOffset?)s.ReceivedAt),
        }).ToListAsync(ct);
        var names = await actorNames.LoadAsync([.. tills.Select(t => t.Till.RequestedBy)], ct);
        return tills.ConvertAll(t => new TillResponse(t.Till.Id, t.Till.Prefix, t.Till.Name, t.Till.LocationId, t.Till.Status.ToString(), t.Till.RequestedAt,
            names[t.Till.RequestedBy], t.LastSaleAt));
    }
}
