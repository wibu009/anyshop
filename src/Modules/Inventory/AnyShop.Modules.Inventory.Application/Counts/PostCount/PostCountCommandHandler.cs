using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Counts;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.Modules.Inventory.Application.Counts.PostCount;

internal sealed class PostCountCommandHandler(
    ICountRepository counts, IStockRepository stock, StockKeeper keeper, ICatalog catalog, TimeProvider clock)
    : ICommandHandler<PostCountCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(PostCountCommand command, CancellationToken ct)
    {
        if (await counts.LockAsync(command.Id, ct) is not { } count)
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
            var compared = line.ExpectedSerials is null
                ? ComparePieces(line, variant, onHand.GetValueOrDefault(variant.Id), missing, extra)
                : await CompareSerialsAsync(count, line, variant, missing, extra, ct);
            if (!compared.IsSuccess)
            {
                return compared.Error;
            }
        }

        var taken = await keeper.TakeOutAsync(MovementReason.Count, count.Id, count.LocationId, missing, UnitStatus.Lost, ct);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        await keeper.BringInAsync(MovementReason.Count, count.Id, count.LocationId, extra, ct);
        return count.Id;
    }

    private static Result ComparePieces(StockCountLine line, VariantInfo variant, decimal onHand, List<StockLine> missing, List<StockLine> extra)
    {
        var difference = line.Counted!.Value - line.Expected;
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

    /// <summary>
    /// A piece that was expected and not found is lost, unless it was sold during the count. A lost piece that was
    /// found is back.
    /// </summary>
    private async Task<Result> CompareSerialsAsync(
        StockCount count, StockCountLine line, VariantInfo variant, List<StockLine> missing, List<StockLine> extra, CancellationToken ct)
    {
        var (expected, counted) = (line.ExpectedSerials!, line.CountedSerials!);
        var units = (await stock.GetUnitsBySerialAsync([variant.Id], [.. expected.Union(counted)], ct)).ToDictionary(u => u.Serial);
        var lost = expected.Except(counted).Select(s => units[s]).Where(u => u.IsInStockAt(count.LocationId)).ToList();
        missing.AddRange(lost.Select(u => new StockLine(variant, 1, u.UnitCost, u.Id)));

        var found = 0;
        foreach (var serial in counted.Except(expected))
        {
            var unit = units.GetValueOrDefault(serial);
            if (unit?.IsInStockAt(count.LocationId) == true)
            {
                // Received while people were counting.
                continue;
            }

            if (unit?.TryFind(count.LocationId) != true)
            {
                return CountErrors.UnknownSerial(variant.Label, serial);
            }

            extra.Add(new StockLine(variant, 1, unit.UnitCost, unit.Id));
            found++;
        }

        line.Post(found - lost.Count);
        return Result.Success;
    }
}
