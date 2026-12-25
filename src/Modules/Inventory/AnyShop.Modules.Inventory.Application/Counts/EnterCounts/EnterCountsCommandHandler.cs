using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Counts;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.Modules.Inventory.Application.Counts.EnterCounts;

internal sealed class EnterCountsCommandHandler(ICountRepository counts, ICurrentAccess access, IStockRepository stock, ICatalog catalog)
    : ICommandHandler<EnterCountsCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(EnterCountsCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var lines = checks.Items(command.Lines, "lines");
        if (checks.Error is { } broken)
        {
            return broken;
        }

        if (await counts.LockAsync(command.Id, ct) is not { } count || !access.Get().CanUse(count.LocationId))
        {
            return CountErrors.NotFound;
        }

        var open = count.CheckOpen();
        if (!open.IsSuccess)
        {
            return open.Error;
        }

        var expected = count.Lines.ToDictionary(l => l.VariantId);
        if (lines.Any(l => !expected.ContainsKey(l.VariantId)))
        {
            return CountErrors.NotInCount;
        }

        // Locked, so it is clear which sales and receipts happened before this count and which come later.
        var ids = lines.Select(l => l.VariantId).Distinct().ToList();
        var variants = await catalog.LockVariantsAsync(ids, ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var lastMovements = await stock.GetLastMovementIdsAsync(ids, ct);
        foreach (var (index, entered) in lines.Index())
        {
            Enter(expected[entered.VariantId], entered, variants.Value[entered.VariantId].Unit, lastMovements.GetValueOrDefault(entered.VariantId), $"lines.{index}", checks);
        }

        return checks.Error is { } error ? error : count.Id;
    }

    private static void Enter(StockCountLine line, CountedLine entered, UnitOfMeasure unit, long lastMovementId, string field, InputChecks checks)
    {
        if (entered.Counted is null && entered.Serials is null)
        {
            line.Clear();
        }
        else if (line.ExpectedSerials is null)
        {
            var isNumber = entered.Counted is >= 0 and <= Quantity.Max && (unit == UnitOfMeasure.Piece ? Quantity.IsWhole(entered.Counted.Value) : Quantity.IsFine(entered.Counted.Value));
            checks.That(isNumber, field, unit == UnitOfMeasure.Piece ? "The count must be a whole number, 0 or more, without dots or commas." : "The count must be 0 or more, with at most three decimals.");
            checks.That(entered.Serials is null, field, "This product has no serial numbers.");
            if (isNumber)
            {
                line.Count(entered.Counted!.Value, lastMovementId);
            }
        }
        else if (entered.Serials?.All(SerialNumber.IsValid) == true)
        {
            line.Count([.. entered.Serials.Select(SerialNumber.Clean).Distinct()], lastMovementId);
        }
        else
        {
            checks.Fail(field, "Give the serial numbers that were found.");
        }
    }
}
