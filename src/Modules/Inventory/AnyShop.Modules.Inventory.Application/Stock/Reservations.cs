using System.Collections.ObjectModel;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.Modules.Inventory.Application.Stock;

/// <summary>Holds goods for online orders. Every caller has locked the variants before. The caller saves the changes.</summary>
internal sealed class Reservations(IStockRepository stock, Batches batches, TimeProvider clock)
{
    /// <summary>
    /// Refused if there is not enough left (rule 3.4). Pieces that were chosen before the variants were locked are
    /// checked again here.
    /// </summary>
    /// <returns>The variants that the order waits for, because the goods are not there yet.</returns>
    public async Task<Result<IReadOnlyCollection<Guid>>> ReserveAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        var levels = (await stock.GetLevelsAsync([.. lines.Select(l => l.Variant.Id).Distinct()], ct)).ToList();
        var units = await GetUnitsAsync(lines.Select(l => l.UnitId), ct);
        var awaited = new HashSet<Guid>();
        var shelf = await batches.OpenAsync(lines, ct, locationId);
        foreach (var line in lines.Where(l => l.Variant.HasStock))
        {
            if (line.UnitId is { } unitId && (await stock.FindActiveReservationAsync(unitId, ct) is not null || !units[unitId].TryReserve(locationId, orderId)))
            {
                return StockErrors.SerialNotInStock(units[unitId].Serial);
            }

            var level = levels.SingleOrDefault(l => l.VariantId == line.Variant.Id && l.LocationId == locationId);
            var expired = line.Variant.HasBatches ? shelf.ExpiredAt(line.Variant.Id, locationId) : 0;
            if (level is null && line.Beyond > 0)
            {
                // The first ones ever are still on their way.
                stock.Add(level = StockLevel.Empty(line.Variant.Id, locationId));
                levels.Add(level);
            }

            if (level?.TryReserve(line.Quantity, expired, line.Beyond) != true)
            {
                return StockErrors.NotEnoughToReserve(line.Variant.Label, Math.Max(0, (level?.Available ?? 0) - expired + line.Beyond));
            }

            if (level.Available - expired < 0)
            {
                awaited.Add(line.Variant.Id);
            }

            stock.Add(StockReservation.Create(orderId, line.Variant.Id, locationId, line.UnitId, line.Quantity, clock.GetUtcNow()));
        }

        return Result.From<IReadOnlyCollection<Guid>>(awaited);
    }

    /// <summary>Makes the goods of an order available again. Safe to repeat.</summary>
    public async Task ReleaseAsync(Guid orderId, CancellationToken ct)
    {
        var reservations = await stock.GetActiveReservationsAsync(orderId, ct);
        var levels = await stock.GetLevelsAsync([.. reservations.Select(r => r.VariantId).Distinct()], ct);
        var units = await GetUnitsAsync(reservations.Select(r => r.UnitId), ct);
        foreach (var reservation in reservations)
        {
            levels.Single(l => l.VariantId == reservation.VariantId && l.LocationId == reservation.LocationId).Release(reservation.Quantity);
            if (reservation.UnitId is { } unitId)
            {
                units[unitId].Release(orderId);
            }

            reservation.Close(clock.GetUtcNow());
        }
    }

    /// <summary>A lost piece is back. If an order still waits for it, nobody else gets it.</summary>
    public async Task HoldAgainAsync(StockUnit unit, CancellationToken ct)
    {
        // At another location, it cannot go to that order. Somebody has to send it there first.
        if (await stock.FindActiveReservationAsync(unit.Id, ct) is { } reservation && reservation.LocationId == unit.LocationId)
        {
            unit.TryReserve(reservation.LocationId, reservation.OrderId);
        }
    }

    private async Task<IReadOnlyDictionary<Guid, StockUnit>> GetUnitsAsync(IEnumerable<Guid?> unitIds, CancellationToken ct)
    {
        var ids = unitIds.OfType<Guid>().ToList();
        return ids.Count == 0 ? new Dictionary<Guid, StockUnit>() : (await stock.GetUnitsAsync(ids, ct)).ToDictionary(u => u.Id);
    }
}
