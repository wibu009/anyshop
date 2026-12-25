using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Counts;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.Modules.Inventory.Application.Counts.StartCount;

internal sealed class StartCountCommandHandler(
    ICountRepository counts, IStockRepository stock, IInventory inventory, ICatalog catalog, IUnitOfWork unitOfWork, ICurrentActor currentActor,
    TimeProvider clock)
    : ICommandHandler<StartCountCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(StartCountCommand command, CancellationToken ct)
    {
        if (command.Id == Guid.Empty)
        {
            return Error.InvalidField("id", "The request needs its own ID.");
        }

        if (await counts.ExistsAsync(command.Id, ct))
        {
            return command.Id;
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        IReadOnlyList<Guid> ids = command.VariantIds is { Count: > 0 } chosen
            ? [.. chosen.Distinct()]
            : await counts.GetStockedVariantIdsAsync(command.LocationId, ct);
        if (ids.Count == 0)
        {
            return CountErrors.NothingToCount;
        }

        // Locked, so what is expected matches the ledger at one moment for all products.
        var variants = await catalog.LockVariantsAsync(ids, ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        if (ids.Select(id => variants.Value[id]).FirstOrDefault(v => !v.HasStock) is { } made)
        {
            return StockErrors.HasNone(made.Label);
        }

        var levels = (await stock.GetLevelsAsync(ids, ct)).Where(l => l.LocationId == command.LocationId).ToDictionary(l => l.VariantId, l => l.OnHand);
        var serials = await counts.GetSerialsInStockAsync(command.LocationId, ids, ct);
        counts.Add(StockCount.Start(command.Id, command.LocationId,
            ids.Select(id => variants.Value[id]).OrderBy(v => v.ProductName, StringComparer.Ordinal).ThenBy(v => v.Sku, StringComparer.Ordinal)
                .Select(v => StockCountLine.Expect(v.Id, levels.GetValueOrDefault(v.Id), v.HasSerials ? [.. serials[v.Id].Order(StringComparer.Ordinal)] : null)),
            currentActor.Get(), clock.GetUtcNow()));
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintException e) when (e.Constraint == UniqueConstraints.OpenCount)
        {
            return CountErrors.AlreadyOpen;
        }

        return command.Id;
    }
}
