using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Stock.GetBatches;

/// <summary>What is left of every batch, and what expires first comes first.</summary>
/// <param name="VariantId">Only one product.</param>
/// <param name="Days">Only what expires within so many days, or has expired.</param>
/// <param name="Code">Only batches whose number has this in it, also those that are sold out: the maker may call them back.</param>
/// <param name="AlsoEmpty">Also what is sold out.</param>
[Requires(Permission.Sell, Permission.ReceiveGoods, Permission.AdjustStock, Permission.ViewLedger)]
public sealed record GetBatchesQuery(Guid? VariantId = null, int? Days = null, string? Code = null, bool AlsoEmpty = false) : IQuery<IReadOnlyList<BatchResponse>>;

/// <param name="ExpiresOn">Null if nobody knows it, because the goods left before they arrived.</param>
/// <param name="DaysLeft">Below zero if it has expired.</param>
/// <param name="IsOnTheWay">Another location of the shop will receive it.</param>
public sealed record BatchResponse(
    Guid Id, Guid VariantId, string Name, string Sku, Guid LocationId, string Location, string Code, DateOnly? ExpiresOn, int? DaysLeft, decimal OnHand, UnitOfMeasure Unit, bool IsOnTheWay);

/// <summary>Which orders got something of a batch, for example because the maker calls it back.</summary>
[Requires(Permission.ViewOrders)]
public sealed record GetBatchOrdersQuery(Guid BatchId, int Skip = 0) : IQuery<BatchOrders>;

/// <param name="Total">All of them. The newest come first, page by page.</param>
public sealed record BatchOrders(int Total, IReadOnlyList<BatchOrder> Orders);

/// <param name="Quantity">What went out with it, also if something came back since.</param>
public sealed record BatchOrder(Guid OrderId, string Number, DateTimeOffset At, decimal Quantity);

internal sealed class GetBatchesQueryHandler(IReadDb db, ICatalog catalog, Batches batches, ICurrentAccess access) : IQueryHandler<GetBatchesQuery, IReadOnlyList<BatchResponse>>
{
    private const int Most = 500;

    public async Task<Result<IReadOnlyList<BatchResponse>>> HandleAsync(GetBatchesQuery query, CancellationToken ct)
    {
        var today = await batches.GetTodayAsync(ct);
        DateOnly? until = query.Days is { } days ? today.AddDays(Math.Clamp(days, 0, 3650)) : null;
        var mine = access.Get().LocationIds;
        var code = query.Code?.Trim().ToLowerInvariant() ?? "";
        var showsEmpty = query.AlsoEmpty || code.Length > 0;
        var found = await db.Query<StockBatch>().Where(b => (showsEmpty || b.OnHand != 0) && (code == "" || b.Code.ToLower().Contains(code)) && (query.VariantId == null || b.VariantId == query.VariantId) && (until == null || b.ExpiresOn <= until) && (mine == null || mine.Contains(b.LocationId)))
            .Join(db.Query<Location>(), b => b.LocationId, l => l.Id, (b, l) => new { Batch = b, l.Name }).OrderBy(x => x.Batch.OnHand == 0).ThenBy(x => x.Batch.ExpiresOn).ThenBy(x => x.Batch.Id).Take(Most).ToListAsync(ct);
        var variants = await catalog.GetVariantsAsync([.. found.Select(x => x.Batch.VariantId).Distinct()], ct);
        return !variants.IsSuccess ? variants.Error : Result.From<IReadOnlyList<BatchResponse>>(found.ConvertAll(x =>
        {
            var (batch, variant) = (x.Batch, variants.Value[x.Batch.VariantId]);
            var isKnown = batch.ExpiresOn != DateOnly.MaxValue;
            return new BatchResponse(batch.Id, variant.Id, variant.Label, variant.Sku, batch.LocationId, x.Name, batch.Code, isKnown ? batch.ExpiresOn : null, isKnown ? batch.ExpiresOn.DayNumber - today.DayNumber : null,
                batch.OnHand, variant.Unit, batch.LocationId == Location.InTransitId);
        }));
    }
}

internal sealed class GetBatchOrdersQueryHandler(IReadDb db, IOrderNames orders, ICurrentAccess access) : IQueryHandler<GetBatchOrdersQuery, BatchOrders>
{
    private const int PageSize = 100;

    public async Task<Result<BatchOrders>> HandleAsync(GetBatchOrdersQuery query, CancellationToken ct)
    {
        if (await db.Query<StockBatch>().SingleOrDefaultAsync(b => b.Id == query.BatchId, ct) is not { } batch || !access.Get().CanUse(batch.LocationId))
        {
            return StockErrors.BatchNotFound;
        }

        // The same box can have been at several locations.
        var mine = access.Get().LocationIds;
        var same = db.Query<StockBatch>().Where(b => b.VariantId == batch.VariantId && b.Code == batch.Code && b.ExpiresOn == batch.ExpiresOn && (mine == null || mine.Contains(b.LocationId))).Select(b => (Guid?)b.Id);
        var sold = db.Query<StockMovement>().Where(m => m.VariantId == batch.VariantId && m.Reason == MovementReason.Sale && same.Contains(m.BatchId)).GroupBy(m => m.SourceId);
        var page = await sold.Select(g => new { OrderId = g.Key, At = g.Max(m => m.CreatedAt), Quantity = -g.Sum(m => m.Quantity) })
            .OrderByDescending(x => x.At).ThenBy(x => x.OrderId).Skip(Math.Max(0, query.Skip)).Take(PageSize).ToListAsync(ct);
        var names = await orders.FindOrdersAsync(page.ConvertAll(x => x.OrderId), ct);
        return new BatchOrders(await sold.CountAsync(ct), [.. page.Where(x => names.ContainsKey(x.OrderId)).Select(x => new BatchOrder(x.OrderId, names[x.OrderId].Number, x.At, x.Quantity))]);
    }
}
