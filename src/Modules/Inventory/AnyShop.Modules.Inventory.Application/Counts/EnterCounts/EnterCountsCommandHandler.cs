using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Counts;

namespace AnyShop.Modules.Inventory.Application.Counts.EnterCounts;

internal sealed class EnterCountsCommandHandler(ICountRepository counts) : ICommandHandler<EnterCountsCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(EnterCountsCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var lines = checks.Items(command.Lines, "lines");
        if (checks.Error is { } broken)
        {
            return broken;
        }

        if (await counts.LockAsync(command.Id, ct) is not { } count)
        {
            return CountErrors.NotFound;
        }

        var open = count.CheckOpen();
        if (!open.IsSuccess)
        {
            return open.Error;
        }

        var expected = count.Lines.ToDictionary(l => l.VariantId);
        foreach (var (index, entered) in lines.Index())
        {
            if (!expected.TryGetValue(entered.VariantId, out var line))
            {
                return CountErrors.NotInCount;
            }

            if (entered.Counted is null && entered.Serials is null)
            {
                line.Clear();
                continue;
            }

            var field = $"lines.{index}";
            if (line.ExpectedSerials is null)
            {
                checks.That(entered.Counted is >= 0 and <= Quantity.Max && entered.Counted.Value.Scale == 0, field, "The count must be a whole number, 0 or more.");
                checks.That(entered.Serials is null, field, "This product has no serial numbers.");
            }
            else
            {
                checks.That(entered.Serials?.All(SerialNumber.IsValid) == true, field, "Give the serial numbers that were found.");
            }

            if (checks.Error is null)
            {
                if (line.ExpectedSerials is null)
                {
                    line.Count(entered.Counted!.Value);
                }
                else
                {
                    line.Count([.. entered.Serials!.Select(SerialNumber.Clean).Distinct()]);
                }
            }
        }

        return checks.Error is { } error ? error : count.Id;
    }
}
