using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Offline.SyncSale;
using AnyShop.Modules.Orders.Domain.Offline;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Offline.GetOfflineSales;

internal sealed class GetOfflineSalesQueryHandler(IReadDb db, ICatalog catalog, IActorNames actorNames, ICurrentAccess access)
    : IQueryHandler<GetOfflineSalesQuery, IReadOnlyList<OfflineSaleResponse>>
{
    private const int Most = 200;

    public async Task<Result<IReadOnlyList<OfflineSaleResponse>>> HandleAsync(GetOfflineSalesQuery query, CancellationToken ct)
    {
        var locationIds = access.Get().LocationIds;
        var rows = await db.Query<OfflineSale>()
            .Where(s => !query.OpenOnly || (s.ReviewedAt == null && (s.Status == OfflineSaleStatus.Waiting || s.Problems.Count > 0)))
            .Join(db.Query<OfflineTill>(), s => s.TillId, t => t.Id, (sale, till) => new { Sale = sale, Till = till })
            .Where(x => locationIds == null || locationIds.Contains(x.Till.LocationId))
            .OrderByDescending(x => x.Sale.ReceivedAt).ThenByDescending(x => x.Sale.Id).Take(Most).ToListAsync(ct);
        var sent = rows.ToDictionary(x => x.Sale.Id, x => JsonSerializer.Deserialize<SyncSaleCommand>(x.Sale.Content)!);
        // Products are never deleted, but a sale that waits may name one that never existed.
        var known = (await catalog.GetAllAsync(ct)).ToDictionary(v => v.Variant.Id, v => v.Variant.Label);
        var names = await actorNames.LoadAsync(
            [.. rows.Select(x => SellerOf(x.Sale)), .. rows.Select(x => x.Sale.ReviewedBy).OfType<Actor>()], ct);
        return rows.ConvertAll(x => new OfflineSaleResponse(x.Sale.Id, x.Sale.Number, x.Till.Name, x.Sale.Status.ToString(),
            x.Sale.Status == OfflineSaleStatus.Recorded, x.Sale.NeedsReview, x.Sale.Total, x.Sale.SoldAt, names[SellerOf(x.Sale)], x.Sale.ReceivedAt, x.Sale.Problems,
            sent[x.Sale.Id].Lines!.ConvertAll(l => new OfflineSaleLineResponse(known.GetValueOrDefault(l.VariantId, "Unknown product"), l.Serial, l.Quantity ?? 1,
                l.UnitPrice!.Value)),
            x.Sale.ReviewedAt, x.Sale.ReviewedBy is null ? null : names[x.Sale.ReviewedBy], x.Sale.ReviewNote));
    }

    private static Actor SellerOf(OfflineSale sale) => sale.ReceivedBy.Id == sale.SoldBy ? sale.ReceivedBy : new(ActorType.Human, sale.SoldBy, OnBehalfOfId: null);
}
