using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Reports.GetLastSales;

internal sealed class GetLastSalesQueryHandler(IReadDb db, ICurrentAccess currentAccess) : IQueryHandler<GetLastSalesQuery, IReadOnlyList<LastSale>>
{
    public async Task<Result<IReadOnlyList<LastSale>>> HandleAsync(GetLastSalesQuery query, CancellationToken ct)
    {
        var locationIds = currentAccess.Get().LocationIds;
        return await db.Query<Order>()
            .Where(o => o.HandedOverAt != null && (query.LocationId == null || o.LocationId == query.LocationId) && (locationIds == null || locationIds.Contains(o.LocationId)))
            .SelectMany(o => o.Lines, (o, l) => new { l.VariantId, At = o.HandedOverAt!.Value })
            .GroupBy(x => x.VariantId).Select(g => new LastSale(g.Key, g.Max(x => x.At))).ToListAsync(ct);
    }
}
