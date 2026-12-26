using System.Collections.ObjectModel;
using AnyShop.Common.Application;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Application.Stock;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.Modules.Inventory.Application;

/// <summary>
/// Moves goods in and out, and keeps the levels, the units, the ledger and the average cost in step. Every
/// operation has locked the variants before it comes here. The caller saves the changes.
/// </summary>
internal sealed class StockKeeper(IStockRepository stock, ICatalog catalog, Batches batches, ICurrentActor currentActor, TimeProvider clock)
{
    /// <summary>Takes goods out. Refused if there is not enough (rule 3.4).</summary>
    /// <param name="unitStatus">What pieces with a serial number become.</param>
    /// <param name="leaveReserved">Do not touch goods that online orders hold.</param>
    /// <param name="actor">Who did it, if it is not the one who sent the request.</param>
    /// <param name="onlyGood">Nothing that has expired, as for a sale.</param>
    public async Task<Result> TakeOutAsync(
        MovementReason reason, Guid sourceId, Guid locationId, IReadOnlyCollection<StockLine> lines, UnitStatus unitStatus,
        bool leaveReserved, CancellationToken ct, Actor? actor = null, bool onlyGood = false)
    {
        lines = OnlyStocked(lines);
        var levels = await GetLevelsAsync(lines, ct);
        var units = await GetUnitsAsync(lines, ct);
        var shelf = await batches.OpenAsync(lines, ct, locationId);
        var isSale = onlyGood || reason == MovementReason.Sale;
        foreach (var line in lines)
        {
            if (line.UnitId is { } unitId && !units[unitId].TryLeave(locationId, unitStatus, unitStatus == UnitStatus.Sold ? sourceId : null))
            {
                return StockErrors.SerialNotInStock(units[unitId].Serial);
            }

            var level = levels.SingleOrDefault(l => l.VariantId == line.Variant.Id && l.LocationId == locationId);
            // Nobody sells what has expired (rule 2.16). An order that holds goods can never get those either.
            var expired = line.Variant.HasBatches ? shelf.ExpiredAt(line.Variant.Id, locationId) : 0;
            var free = Math.Max(0, ((leaveReserved ? level?.Available : level?.OnHand) ?? 0) - expired)
                + (line.BatchId is { } batchId ? shelf.ExpiredIn(batchId, locationId) : isSale && line.GoneSince is null ? 0 : expired);
            if (free < line.Quantity || level?.TryRemove(line.Quantity, leaveReserved: false) != true)
            {
                return StockErrors.Insufficient(line.Variant.Label, line.Variant.Sku, free, line.Quantity, isSale ? expired : 0);
            }

            if (!line.Variant.HasBatches)
            {
                Record(line, locationId, -line.Quantity, reason, sourceId, actor);
                continue;
            }

            if (shelf.Take(line, locationId, alsoExpired: !isSale) is not { } parts)
            {
                return StockErrors.NotInBatch(line.Variant.Label, line.Quantity);
            }

            foreach (var (batch, quantity) in parts)
            {
                Record(line, locationId, -quantity, reason, sourceId, actor, batch.Id);
            }
        }

        return Result.Success;
    }

    /// <summary>Takes out what was sold without a connection. It is gone, so nothing is refused (rule 8.2).</summary>
    /// <returns>What does not fit, in words.</returns>
    public async Task<IReadOnlyList<string>> TakeOutInAnyCaseAsync(
        Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct, Actor? actor = null)
    {
        lines = OnlyStocked(lines);
        var levels = (await GetLevelsAsync(lines, ct)).ToList();
        var units = await GetUnitsAsync(lines, ct);
        var shelf = await batches.OpenAsync(lines, ct, locationId);
        var problems = new List<string>();
        foreach (var line in lines)
        {
            if (line.UnitId is { } unitId && !units[unitId].TryLeaveInAnyCase(locationId, orderId))
            {
                // Nobody knows which of two sales is right. The piece can leave the stock only once.
                problems.Add($"{line.Variant.Label}, serial number {units[unitId].Serial}: it was not in stock here, so it may have been sold twice. The stock stays as it is.");
                continue;
            }

            var level = levels.SingleOrDefault(l => l.VariantId == line.Variant.Id && l.LocationId == locationId);
            if (level is null)
            {
                level = StockLevel.Empty(line.Variant.Id, locationId);
                stock.Add(level);
                levels.Add(level);
            }

            level.RemoveInAnyCase(line.Quantity);
            foreach (var (batchId, quantity) in line.Variant.HasBatches ? (await shelf.TakeInAnyCaseAsync(line, locationId, ct)).Select(p => ((Guid?)p.Batch.Id, p.Quantity)) : [(null, line.Quantity)])
            {
                Record(line, locationId, -quantity, MovementReason.Sale, orderId, actor, batchId);
            }

            if (level.OnHand < 0)
            {
                problems.Add($"{line.Variant.Label}: the stock is {DecimalText.Format(level.OnHand)} now. Count it.");
            }
            else if (level.Available < 0)
            {
                problems.Add($"{line.Variant.Label}: online orders wait for {DecimalText.Format(-level.Available)} more than there is.");
            }
        }

        return problems;
    }

    /// <summary>
    /// Moves goods between two locations. The average cost stays, because the shop has the same goods as before. Refused if
    /// there is not enough that nobody holds.
    /// </summary>
    public async Task<Result> MoveAsync(Guid sourceId, Guid fromId, Guid toId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        var levels = (await GetLevelsAsync(lines, ct)).ToList();
        var units = await GetUnitsAsync(lines, ct);
        var shelf = await batches.OpenAsync(lines, ct, fromId, toId);
        foreach (var line in lines)
        {
            if (line.UnitId is { } unitId && !units[unitId].TryMove(fromId, toId))
            {
                return StockErrors.SerialNotInStock(units[unitId].Serial);
            }

            var from = levels.SingleOrDefault(l => l.VariantId == line.Variant.Id && l.LocationId == fromId);
            // What arrives says its batch, also if it expired on the way.
            var expired = line.Variant.HasBatches && line.BatchId is null ? shelf.ExpiredAt(line.Variant.Id, fromId) : 0;
            if (from?.TryRemove(line.Quantity, leaveReserved: true, expired) != true)
            {
                return StockErrors.Insufficient(line.Variant.Label, line.Variant.Sku, Math.Max(0, (from?.Available ?? 0) - expired), line.Quantity, expired);
            }

            var to = levels.SingleOrDefault(l => l.VariantId == line.Variant.Id && l.LocationId == toId);
            if (to is null)
            {
                to = StockLevel.Empty(line.Variant.Id, toId);
                stock.Add(to);
                levels.Add(to);
            }

            to.Add(line.Quantity);
            if (!line.Variant.HasBatches)
            {
                Record(line, fromId, -line.Quantity, MovementReason.Transfer, sourceId);
                Record(line, toId, line.Quantity, MovementReason.Transfer, sourceId);
                continue;
            }

            if (shelf.Take(line, fromId, alsoExpired: false) is not { } parts)
            {
                return StockErrors.NotInBatch(line.Variant.Label, line.Quantity);
            }

            foreach (var (batch, quantity) in parts)
            {
                Record(line, fromId, -quantity, MovementReason.Transfer, sourceId, batchId: batch.Id);
                foreach (var (arrived, part) in await shelf.PutAsync(line with { Quantity = quantity, Lot = new Lot(batch.Code, batch.ExpiresOn) }, toId, ct))
                {
                    Record(line, toId, part, MovementReason.Transfer, sourceId, batchId: arrived.Id);
                }
            }
        }

        return Result.Success;
    }

    /// <summary>Brings goods in at the cost of each line, which moves the average cost (rules 4.2 and 4.4).</summary>
    public async Task BringInAsync(
        MovementReason reason, Guid sourceId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        lines = OnlyStocked(lines);
        var levels = (await GetLevelsAsync(lines, ct)).ToList();
        var shelf = await batches.OpenAsync(lines, ct, locationId);
        var averages = lines.Select(l => l.Variant).DistinctBy(v => v.Id).ToDictionary(v => v.Id, v => v.AverageCost);
        foreach (var line in lines)
        {
            var variantId = line.Variant.Id;
            var shopLevels = levels.Where(l => l.VariantId == variantId).ToList();
            if (!line.Variant.HasSerials)
            {
                averages[variantId] = MovingAverage.After(
                    shopLevels.Sum(l => l.OnHand), averages[variantId], line.Quantity, line.UnitCost);
                await catalog.SetAverageCostAsync(variantId, averages[variantId], ct);
            }

            var level = shopLevels.SingleOrDefault(l => l.LocationId == locationId);
            if (level is null)
            {
                level = StockLevel.Empty(variantId, locationId);
                stock.Add(level);
                levels.Add(level);
            }

            level.Add(line.Quantity);
            foreach (var (batchId, quantity) in line.Variant.HasBatches ? (await shelf.PutAsync(line, locationId, ct)).Select(p => ((Guid?)p.Batch.Id, p.Quantity)) : [(null, line.Quantity)])
            {
                Record(line, locationId, quantity, reason, sourceId, batchId: batchId);
            }
        }
    }

    public async Task<IReadOnlyDictionary<Guid, StockUnit>> GetUnitsAsync(IEnumerable<StockLine> lines, CancellationToken ct)
    {
        var ids = lines.Where(l => l.UnitId is not null).Select(l => l.UnitId!.Value).ToList();
        return ids.Count == 0 ? new Dictionary<Guid, StockUnit>() : (await stock.GetUnitsAsync(ids, ct)).ToDictionary(u => u.Id);
    }

    private Task<IReadOnlyList<StockLevel>> GetLevelsAsync(IEnumerable<StockLine> lines, CancellationToken ct) =>
        stock.GetLevelsAsync([.. lines.Select(l => l.Variant.Id).Distinct()], ct);

    /// <summary>What is made when somebody orders it never was in the stock, so a sale or a return moves nothing (rule 2.13).</summary>
    private static List<StockLine> OnlyStocked(IReadOnlyCollection<StockLine> lines) => [.. lines.Where(l => l.Variant.HasStock)];

    private void Record(StockLine line, Guid locationId, decimal quantity, MovementReason reason, Guid sourceId, Actor? actor = null, Guid? batchId = null)
    {
        if (line.Variant.HasSerials != line.UnitId is not null)
        {
            // Stock without a piece could never be sold or corrected again.
            throw new InvalidOperationException($"{line.Variant.Sku} must move {(line.Variant.HasSerials ? "piece by piece" : "without pieces")}.");
        }

        if (line.Variant.HasBatches != batchId is not null)
        {
            throw new InvalidOperationException($"{line.Variant.Sku} must move {(line.Variant.HasBatches ? "with its batch" : "without a batch")}.");
        }

        stock.Add(StockMovement.Create(
            line.Variant.Id, locationId, line.UnitId, quantity, line.UnitCost, reason, sourceId, actor ?? currentActor.Get(), clock.GetUtcNow(), batchId));
    }
}
