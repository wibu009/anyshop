using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Transfers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Transfers.GetTransfers;

/// <param name="OpenOnly">Only goods that are still on their way.</param>
/// <param name="Before">The last transfer of the previous page.</param>
[Requires(Permission.MoveStock)]
public sealed record GetTransfersQuery(bool OpenOnly, Guid? Before) : IQuery<IReadOnlyList<TransferResponse>>;

/// <param name="CanReceive">The reader works at the location where the goods go.</param>
/// <param name="CanTakeBack">The reader works at the location that sent them.</param>
public sealed record TransferResponse(
    Guid Id, string From, string To, string? Note, DateTimeOffset SentAt, ActorResponse SentBy, DateTimeOffset? ClosedAt, ActorResponse? ClosedBy, bool CameBack,
    bool CanReceive, bool CanTakeBack, IReadOnlyList<TransferLineResponse> Lines);

public sealed record TransferLineResponse(Guid Id, string Name, string Sku, string? Serial, decimal Quantity, decimal? Arrived);

/// <summary>All open locations by name, because people send goods to places where they do not work.</summary>
[Requires(Permission.MoveStock)]
public sealed record GetPlacesQuery : IQuery<IReadOnlyList<PlaceResponse>>;

public sealed record PlaceResponse(Guid Id, string Name);

internal sealed class GetPlacesQueryHandler(IReadDb db) : IQueryHandler<GetPlacesQuery, IReadOnlyList<PlaceResponse>>
{
    public async Task<Result<IReadOnlyList<PlaceResponse>>> HandleAsync(GetPlacesQuery query, CancellationToken ct) =>
        await db.Query<Location>().Where(l => l.Id != Location.InTransitId && l.ClosedAt == null).OrderBy(l => l.Name).Select(l => new PlaceResponse(l.Id, l.Name)).ToListAsync(ct);
}

internal sealed class GetTransfersQueryHandler(IReadDb db, ICatalog catalog, IActorNames actorNames, ICurrentAccess currentAccess)
    : IQueryHandler<GetTransfersQuery, IReadOnlyList<TransferResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<TransferResponse>>> HandleAsync(GetTransfersQuery query, CancellationToken ct)
    {
        var access = currentAccess.Get();
        var locationIds = access.LocationIds;
        var transfers = db.Query<StockTransfer>()
            .Where(t => (!query.OpenOnly || t.ClosedAt == null) && (locationIds == null || locationIds.Contains(t.FromId) || locationIds.Contains(t.ToId)));
        if (query.Before is { } lastId)
        {
            var lastTime = await db.Query<StockTransfer>().Where(t => t.Id == lastId).Select(t => (DateTimeOffset?)t.SentAt).SingleOrDefaultAsync(ct);
            transfers = transfers.Where(t => t.SentAt < lastTime || (t.SentAt == lastTime && t.Id.CompareTo(lastId) < 0));
        }

        var page = await transfers.Include(t => t.Lines).OrderByDescending(t => t.SentAt).ThenByDescending(t => t.Id).Take(PageSize).ToListAsync(ct);
        var variants = await catalog.GetVariantsAsync([.. page.SelectMany(t => t.Lines).Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var unitIds = page.SelectMany(t => t.Lines).Select(l => l.UnitId).OfType<Guid>().ToList();
        var serials = await db.Query<StockUnit>().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Serial, ct);
        var places = await db.Query<Location>().ToDictionaryAsync(l => l.Id, l => l.Name, ct);
        var names = await actorNames.LoadAsync([.. page.Select(t => t.SentBy), .. page.Select(t => t.ClosedBy).OfType<Common.Domain.Actor>()], ct);
        return page.ConvertAll(t => new TransferResponse(t.Id, places[t.FromId], places[t.ToId], t.Note, t.SentAt, names[t.SentBy], t.ClosedAt,
            t.ClosedBy is null ? null : names[t.ClosedBy], t.CameBack, t.ClosedAt is null && access.CanUse(t.ToId), t.ClosedAt is null && access.CanUse(t.FromId),
            [
                .. t.Lines.OrderBy(l => l.Id).Select(l => new TransferLineResponse(l.Id, variants.Value[l.VariantId].Label, variants.Value[l.VariantId].Sku,
                    l.UnitId is { } unitId ? serials[unitId] : null, l.Quantity, l.Arrived)),
            ]));
    }
}
