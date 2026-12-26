using System.Collections.ObjectModel;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Application.Stock;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Counts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application;

internal sealed class InventoryService(
    StockKeeper keeper, Batches batches, Reservations reservations, IStockRepository stock, ILocationRepository locations, ICurrentAccess access, IReadDb db, IUnitOfWork unitOfWork) : IInventory
{
    public async Task<Result> CheckLocationAsync(Guid locationId, CancellationToken ct, bool alsoClosed = false) =>
        await locations.FindAsync(locationId, ct) is not { } location ? LocationErrors.NotChosen
        : !access.Get().CanUse(locationId) ? LocationErrors.NotYours
        : location.ClosedAt is not null && !alsoClosed ? LocationErrors.Closed
        : Result.Success;

    public Task<PlaceInfo> GetPlaceAsync(Guid locationId, CancellationToken ct) =>
        db.Query<Location>().Where(l => l.Id == locationId)
            .Select(l => new PlaceInfo(l.Name, l.Address, l.Latitude != null ? new MapPoint(l.Latitude.Value, l.Longitude!.Value) : null, l.ClosedAt != null)).SingleAsync(ct);

    public Task<Guid?> FindLocationAsync(string name, CancellationToken ct) =>
        db.Query<Location>().Where(l => l.Name == name).Select(l => (Guid?)l.Id).SingleOrDefaultAsync(ct);

    public async Task<Result<IReadOnlyDictionary<SerialNumber, UnitInfo>>> FindUnitsAsync(
        Guid locationId, IReadOnlyCollection<SerialNumber> serials, CancellationToken ct, bool alsoReserved = false)
    {
        var found = serials.Count == 0
            ? []
            : (await stock.GetUnitsBySerialAsync([.. serials.Select(s => s.VariantId)], [.. serials.Select(s => s.Serial)], ct))
                .Where(u => alsoReserved ? u.IsOnHandAt(locationId) : u.IsInStockAt(locationId)).ToDictionary(u => new SerialNumber(u.VariantId, u.Serial), ToInfo);
        if (serials.FirstOrDefault(s => !found.ContainsKey(s)) is { } missing)
        {
            var isReserved = await db.Query<StockUnit>().AnyAsync(u => u.VariantId == missing.VariantId && u.Serial == missing.Serial
                && u.LocationId == locationId && u.Status == UnitStatus.Reserved, ct);
            return isReserved ? StockErrors.SerialReserved(missing.Serial) : StockErrors.SerialNotInStock(missing.Serial);
        }

        return Result.From<IReadOnlyDictionary<SerialNumber, UnitInfo>>(found);
    }

    public async Task<UnitInfo?> FindUnitAsync(Guid locationId, string serial, CancellationToken ct)
    {
        var clean = SerialNumber.Clean(serial);
        // Two products can have a piece with the same number. Then a scan does not say which one it is.
        var found = await db.Query<StockUnit>()
            .Where(u => u.Serial == clean && u.LocationId == locationId && u.Status == UnitStatus.InStock).Take(2).ToListAsync(ct);
        return found.Count == 1 ? ToInfo(found[0]) : null;
    }

    public async Task<Result> IssueForSaleAsync(
        Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        var taken = await keeper.TakeOutAsync(MovementReason.Sale, orderId, locationId, lines, UnitStatus.Sold, leaveReserved: true, ct);
        if (taken.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        return taken;
    }

    public async Task<IReadOnlyList<UnitInfo>> GetFreeUnitsAsync(Guid locationId, CancellationToken ct) =>
        [.. (await db.Query<StockUnit>().Where(u => u.LocationId == locationId && u.Status == UnitStatus.InStock).OrderBy(u => u.Id).ToListAsync(ct)).Select(ToInfo)];

    public async Task<IReadOnlyDictionary<SerialNumber, (UnitInfo Unit, bool IsHere)>> FindAnyUnitsAsync(
        Guid locationId, IReadOnlyCollection<SerialNumber> serials, CancellationToken ct) =>
        serials.Count == 0 ? new Dictionary<SerialNumber, (UnitInfo Unit, bool IsHere)>()
        : (await stock.GetUnitsBySerialAsync([.. serials.Select(s => s.VariantId)], [.. serials.Select(s => s.Serial)], ct))
            .ToDictionary(u => new SerialNumber(u.VariantId, u.Serial), u => (ToInfo(u), u.IsOnHandAt(locationId)));

    public async Task<IReadOnlyCollection<Guid>> GetCountedSinceAsync(
        Guid locationId, IReadOnlyCollection<Guid> variantIds, DateTimeOffset since, CancellationToken ct) =>
        await db.Query<StockCount>().Where(c => c.LocationId == locationId && c.Status == CountStatus.Posted && c.FinishedAt > since)
            .SelectMany(c => c.Lines).Where(l => variantIds.Contains(l.VariantId)).Select(l => l.VariantId).Distinct().ToListAsync(ct);

    public async Task<IReadOnlyList<string>> IssueForOfflineSaleAsync(
        Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        var problems = await keeper.TakeOutInAnyCaseAsync(orderId, locationId, lines, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return problems;
    }

    public async Task UseIngredientsAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct, Actor? actor = null)
    {
        // An open order can name an ingredient whose type is counted by serial number by now. Nobody knows which piece it was.
        var counted = lines.Where(l => !l.Variant.HasSerials).ToList();
        if (counted.Count > 0)
        {
            await keeper.TakeOutInAnyCaseAsync(orderId, locationId, counted, ct, actor);
            await unitOfWork.SaveChangesAsync(ct);
        }
    }

    public async Task<IReadOnlyCollection<Guid>> GetOrdersWithMissingGoodsAsync(IReadOnlyCollection<Guid> orderIds, CancellationToken ct)
    {
        var today = await batches.GetTodayAsync(ct);
        return await db.Query<StockReservation>().Where(r => r.ClosedAt == null && orderIds.Contains(r.OrderId))
            .Where(r => r.UnitId != null
                ? db.Query<StockUnit>().Any(u => u.Id == r.UnitId && (u.Status != UnitStatus.Reserved || u.OrderId != r.OrderId))
                : db.Query<StockLevel>().Any(l => l.VariantId == r.VariantId && l.LocationId == r.LocationId
                    && l.OnHand - db.Query<StockBatch>().Where(b => b.VariantId == l.VariantId && b.LocationId == l.LocationId && b.ExpiresOn < today).Sum(b => b.OnHand)
                        // Whoever ordered first gets the goods first.
                        < db.Query<StockReservation>().Where(o => o.ClosedAt == null && o.VariantId == r.VariantId && o.LocationId == r.LocationId && o.Id.CompareTo(r.Id) <= 0).Sum(o => o.Quantity)))
            .Select(r => r.OrderId).Distinct().ToListAsync(ct);
    }

    /// <summary>Goods that are there, but only enough for the orders that came before this one (rule 5.26).</summary>
    private async Task<Guid?> FindPromisedAsync(Guid orderId, CancellationToken ct)
    {
        var today = await batches.GetTodayAsync(ct);
        return await db.Query<StockReservation>().Where(r => r.OrderId == orderId && r.ClosedAt == null && r.UnitId == null)
            .Select(r => new
            {
                r.VariantId,
                Left = db.Query<StockLevel>().Where(l => l.VariantId == r.VariantId && l.LocationId == r.LocationId).Sum(l => l.OnHand)
                    - db.Query<StockBatch>().Where(b => b.VariantId == r.VariantId && b.LocationId == r.LocationId && b.ExpiresOn < today).Sum(b => b.OnHand),
                Own = db.Query<StockReservation>().Where(o => o.ClosedAt == null && o.OrderId == orderId && o.VariantId == r.VariantId).Sum(o => o.Quantity),
                Earlier = db.Query<StockReservation>().Where(o => o.ClosedAt == null && o.OrderId != orderId && o.VariantId == r.VariantId && o.LocationId == r.LocationId && o.Id.CompareTo(r.Id) < 0).Sum(o => o.Quantity),
            })
            // If there is not even enough for this one alone, the stock says how much is missing.
            .Where(r => r.Left >= r.Own && r.Left < r.Own + r.Earlier).Select(r => (Guid?)r.VariantId).FirstOrDefaultAsync(ct);
    }

    public Task<Guid?> FindOnlineLocationAsync(CancellationToken ct) =>
        db.Query<Location>().Where(l => l.SellsOnline).Select(l => (Guid?)l.Id).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<UnitInfo>> FindFreeUnitsAsync(Guid locationId, Guid variantId, int count, CancellationToken ct) =>
        [.. (await db.Query<StockUnit>()
            .Where(u => u.VariantId == variantId && u.LocationId == locationId && u.Status == UnitStatus.InStock && u.Price == null)
            // An order at another location may still wait for this very piece.
            .Where(u => !db.Query<StockReservation>().Any(r => r.UnitId == u.Id && r.ClosedAt == null))
            .OrderBy(u => u.Id).Take(count).ToListAsync(ct)).Select(ToInfo)];

    public async Task<Result<IReadOnlyCollection<Guid>>> ReserveAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        var reserved = await reservations.ReserveAsync(orderId, locationId, lines, ct);
        if (reserved.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        return reserved;
    }

    public async Task ReleaseAsync(Guid orderId, CancellationToken ct)
    {
        await reservations.ReleaseAsync(orderId, ct);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<Result> IssueReservedAsync(
        Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct, Actor? actor = null)
    {
        // What has left already is gone, whoever waited longer.
        if (lines.All(l => l.GoneSince is null) && await FindPromisedAsync(orderId, ct) is { } promised)
        {
            return StockErrors.PromisedToOthers(lines.First(l => l.Variant.Id == promised).Variant.Label);
        }

        await reservations.ReleaseAsync(orderId, ct);
        var taken = await keeper.TakeOutAsync(MovementReason.Sale, orderId, locationId, lines, UnitStatus.Sold, leaveReserved: false, ct, actor);
        if (taken.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        return taken;
    }

    public async Task<Result> TakeBackAsync(
        Guid returnId, Guid orderId, IReadOnlyCollection<Guid> earlierReturnIds, Guid locationId, IReadOnlyCollection<TakenBackLine> lines, CancellationToken ct)
    {
        var units = await keeper.GetUnitsAsync(lines.Select(l => l.Line), ct);
        foreach (var (line, isResellable, isLost) in lines)
        {
            if (line.UnitId is { } unitId && !units[unitId].TryTakeBack(orderId, locationId, isResellable ? UnitStatus.InStock : isLost ? UnitStatus.Lost : UnitStatus.Damaged))
            {
                return StockErrors.SerialNotSold(units[unitId].Serial);
            }
        }

        // An online order may still wait for a piece that was sold without a connection. It gets it back first.
        foreach (var (line, _, _) in lines.Where(l => l.IsResellable && l.Line.UnitId is not null))
        {
            await reservations.HoldAgainAsync(units[line.UnitId!.Value], ct);
        }

        // Goods go back into the batch that they came from.
        var sent = await batches.FindSentAsync(orderId, earlierReturnIds, lines.Select(l => l.Line), roadId: null, ct);

        // A piece from an offline sale that the books did not know. The shop receives it again, so it gets a cost.
        await keeper.BringInAsync(MovementReason.Return, returnId, locationId,
            [.. lines.Where(l => l.IsResellable && (l.Line.UnitId is not null || !l.Line.Variant.HasSerials)).SelectMany(l => sent.Split(l.Line))], ct);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success;
    }

    private static UnitInfo ToInfo(StockUnit u) => new(u.Id, u.VariantId, u.Serial, u.UnitCost, u.Price);
}
