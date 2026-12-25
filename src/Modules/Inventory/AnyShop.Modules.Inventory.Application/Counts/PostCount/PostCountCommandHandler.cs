using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Application.Stock;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Counts;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Transfers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Counts.PostCount;

internal sealed class PostCountCommandHandler(
    ICountRepository counts, ICurrentAccess access, IStockRepository stock, Reservations reservations, StockKeeper keeper, ICatalog catalog, TimeProvider clock, IReadDb db)
    : ICommandHandler<PostCountCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(PostCountCommand command, CancellationToken ct)
    {
        if (await counts.LockAsync(command.Id, ct) is not { } count || !access.Get().CanUse(count.LocationId))
        {
            return CountErrors.NotFound;
        }

        if (count.Status == CountStatus.Posted)
        {
            return count.Id;
        }

        var finished = count.Finish(CountStatus.Posted, clock.GetUtcNow());
        if (!finished.IsSuccess)
        {
            return finished.Error;
        }

        var lines = count.Lines.Where(l => l.Counted is not null).ToList();
        var variants = await catalog.LockVariantsAsync([.. lines.Select(l => l.VariantId)], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var (missing, extra) = (new List<StockLine>(), new List<StockLine>());
        var onHand = (await stock.GetLevelsAsync([.. lines.Select(l => l.VariantId)], ct))
            .Where(l => l.LocationId == count.LocationId).ToDictionary(l => l.VariantId, l => l.OnHand);
        foreach (var line in lines)
        {
            var variant = variants.Value[line.VariantId];
            if (!variant.HasStock || variant.HasSerials != line.ExpectedSerials is not null)
            {
                return CountErrors.TrackingChanged(variant.Label);
            }

            // What happened after the product was counted is right already and stays as it is (rule 3.6).
            var later = await stock.GetMovementsAfterAsync(variant.Id, count.LocationId, line.CountedAfterMovementId!.Value, ct);
            var compared = variant.HasSerials
                ? await ComparePiecesAsync(count, line, variant, [.. later.Select(m => m.UnitId)], missing, extra, ct)
                : CompareQuantity(line, variant, onHand.GetValueOrDefault(variant.Id), later.Sum(m => m.Quantity), missing, extra);
            if (!compared.IsSuccess)
            {
                return compared.Error;
            }
        }

        // Goods that arrived but were not received yet would count twice.
        var extraIds = extra.ConvertAll(l => l.Variant.Id);
        if (extra.Count > 0 && await db.Query<StockTransfer>().Where(t => t.ClosedAt == null && t.ToId == count.LocationId).SelectMany(t => t.Lines)
            .Where(l => extraIds.Contains(l.VariantId)).Select(l => (Guid?)l.VariantId).FirstOrDefaultAsync(ct) is { } coming)
        {
            return CountErrors.OnItsWay(variants.Value[coming].Label);
        }

        var taken = await keeper.TakeOutAsync(MovementReason.Count, count.Id, count.LocationId, missing, UnitStatus.Lost, leaveReserved: false, ct);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        await keeper.BringInAsync(MovementReason.Count, count.Id, count.LocationId, extra, ct);
        return count.Id;
    }

    /// <param name="movedLater">What came in, minus what went out, since the product was counted.</param>
    private static Result CompareQuantity(
        StockCountLine line, VariantInfo variant, decimal onHand, decimal movedLater, List<StockLine> missing, List<StockLine> extra)
    {
        var difference = line.Counted!.Value - (onHand - movedLater);
        if (onHand + difference < 0)
        {
            return CountErrors.Impossible(variant.Label, onHand, difference);
        }

        if (difference != 0)
        {
            // Goods that turn up are worth what the others cost, so the average cost stays the same.
            (difference < 0 ? missing : extra).Add(new StockLine(variant, Math.Abs(difference), variant.AverageCost));
        }

        line.Post(difference);
        return Result.Success;
    }

    /// <summary>A piece in stock that was not found is lost. A lost piece that was found is back.</summary>
    /// <param name="movedLater">Pieces that moved since the product was counted. The count says nothing about them.</param>
    private async Task<Result> ComparePiecesAsync(
        StockCount count, StockCountLine line, VariantInfo variant, HashSet<Guid?> movedLater, List<StockLine> missing, List<StockLine> extra,
        CancellationToken ct)
    {
        var counted = line.CountedSerials!.ToHashSet();
        var inStock = await stock.GetUnitsOnHandAsync(variant.Id, count.LocationId, ct);
        var lost = inStock.Where(u => !counted.Contains(u.Serial) && !movedLater.Contains(u.Id)).ToList();
        missing.AddRange(lost.Select(u => new StockLine(variant, 1, u.UnitCost, u.Id)));

        var found = 0;
        counted.ExceptWith(inStock.Select(u => u.Serial));
        var others = (await stock.GetUnitsBySerialAsync([variant.Id], counted, ct)).ToDictionary(u => u.Serial);
        foreach (var serial in counted.Order(StringComparer.Ordinal))
        {
            var unit = others.GetValueOrDefault(serial);
            if (unit is not null && movedLater.Contains(unit.Id))
            {
                continue;
            }

            if (unit?.TryFind(count.LocationId) != true)
            {
                return CountErrors.UnknownSerial(variant.Label, serial);
            }

            await reservations.HoldAgainAsync(unit, ct);
            extra.Add(new StockLine(variant, 1, unit.UnitCost, unit.Id));
            found++;
        }

        line.Post(found - lost.Count);
        return Result.Success;
    }
}
