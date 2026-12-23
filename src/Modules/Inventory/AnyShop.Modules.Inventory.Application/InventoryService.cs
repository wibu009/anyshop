using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;

namespace AnyShop.Modules.Inventory.Application;

internal sealed class InventoryService(
    StockKeeper keeper, IStockRepository stock, ILocationRepository locations, ICurrentAccess access, IReadDb db, IUnitOfWork unitOfWork) : IInventory
{
    public async Task<Result> CheckLocationAsync(Guid locationId, CancellationToken ct) =>
        !await locations.ExistsAsync(locationId, ct) ? LocationErrors.NotChosen
        : access.Get().CanUse(locationId) ? Result.Success
        : LocationErrors.NotYours;

    public Task<Guid?> FindLocationAsync(string name, CancellationToken ct) =>
        db.Query<Location>().Where(l => l.Name == name).Select(l => (Guid?)l.Id).SingleOrDefaultAsync(ct);

    public async Task<Result<IReadOnlyDictionary<SerialNumber, UnitInfo>>> FindUnitsAsync(
        Guid locationId, IReadOnlyCollection<SerialNumber> serials, CancellationToken ct)
    {
        var found = serials.Count == 0
            ? []
            : (await stock.GetUnitsBySerialAsync([.. serials.Select(s => s.VariantId)], [.. serials.Select(s => s.Serial)], ct))
                .Where(u => u.IsInStockAt(locationId)).ToDictionary(u => new SerialNumber(u.VariantId, u.Serial), ToInfo);
        return serials.FirstOrDefault(s => !found.ContainsKey(s)) is { } missing
            ? StockErrors.SerialNotInStock(missing.Serial)
            : Result.From<IReadOnlyDictionary<SerialNumber, UnitInfo>>(found);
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
        var taken = await keeper.TakeOutAsync(MovementReason.Sale, orderId, locationId, lines, UnitStatus.Sold, ct);
        if (taken.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        return taken;
    }

    public async Task<Result> TakeBackAsync(
        Guid returnId, Guid orderId, Guid locationId, IReadOnlyCollection<TakenBackLine> lines, CancellationToken ct)
    {
        var units = await keeper.GetUnitsAsync(lines.Select(l => l.Line), ct);
        foreach (var (line, isResellable) in lines)
        {
            if (line.UnitId is { } unitId && !units[unitId].TryTakeBack(orderId, locationId, isResellable))
            {
                return StockErrors.SerialNotSold(units[unitId].Serial);
            }
        }

        await keeper.BringInAsync(MovementReason.Return, returnId, locationId, [.. lines.Where(l => l.IsResellable).Select(l => l.Line)], ct);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success;
    }

    private static UnitInfo ToInfo(StockUnit u) => new(u.Id, u.VariantId, u.Serial, u.UnitCost, u.Price);
}
