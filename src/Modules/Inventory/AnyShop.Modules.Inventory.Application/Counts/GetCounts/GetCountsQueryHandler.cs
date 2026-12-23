using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.Counts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Counts.GetCounts;

internal sealed class GetCountsQueryHandler(IReadDb db, IActorNames actorNames)
    : IQueryHandler<GetCountsQuery, IReadOnlyList<CountSummaryResponse>>
{
    private const int MaxCounts = 100;

    public async Task<Result<IReadOnlyList<CountSummaryResponse>>> HandleAsync(GetCountsQuery query, CancellationToken ct)
    {
        var counts = await db.Query<StockCount>()
            .OrderByDescending(c => c.Status == CountStatus.Open).ThenByDescending(c => c.StartedAt).Take(MaxCounts)
            .Select(c => new { c.Id, c.LocationId, c.Status, c.StartedAt, c.FinishedAt, c.Actor, Lines = c.Lines.Count })
            .ToListAsync(ct);
        var names = await actorNames.LoadAsync(counts.Select(c => c.Actor), ct);
        return counts.ConvertAll(c => new CountSummaryResponse(
            c.Id, c.LocationId, c.Status.ToString(), c.StartedAt, c.FinishedAt, names[c.Actor], c.Lines));
    }
}
