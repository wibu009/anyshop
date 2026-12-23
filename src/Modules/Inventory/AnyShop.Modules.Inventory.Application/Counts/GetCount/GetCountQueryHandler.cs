using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.Counts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Counts.GetCount;

internal sealed class GetCountQueryHandler(IReadDb db, IActorNames actorNames, ICurrentAccess access) : IQueryHandler<GetCountQuery, CountResponse>
{
    public async Task<Result<CountResponse>> HandleAsync(GetCountQuery query, CancellationToken ct)
    {
        var count = await db.Query<StockCount>().Include(c => c.Lines).SingleOrDefaultAsync(c => c.Id == query.Id, ct);
        if (count is null || !access.Get().CanUse(count.LocationId))
        {
            return CountErrors.NotFound;
        }

        var names = await actorNames.LoadAsync([count.Actor], ct);
        return new CountResponse(count.Id, count.LocationId, count.Status.ToString(), count.StartedAt, count.FinishedAt, names[count.Actor],
            [.. count.Lines.OrderBy(l => l.Id).Select(l => new CountLineResponse(
                l.VariantId, l.Expected, l.Counted, l.ExpectedSerials, l.CountedSerials, l.Difference))]);
    }
}
