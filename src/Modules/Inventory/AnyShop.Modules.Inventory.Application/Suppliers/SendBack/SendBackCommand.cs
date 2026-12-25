using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Suppliers;

namespace AnyShop.Modules.Inventory.Application.Suppliers.SendBack;

/// <param name="BatchId">Which batch, only for products with batches. Without it, what expires first.</param>
/// <param name="Serial">Only for products that are counted by serial number. Then the quantity can be left out.</param>
public sealed record SendBackLine(Guid VariantId, decimal? Quantity, string? Serial = null, Guid? BatchId = null);

/// <summary>Sends goods back to a supplier. They leave the stock at their cost, and the shop owes the supplier less.</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="Credit">What the supplier gives for all of them. Without it, what they cost.</param>
[Requires(Permission.ReceiveGoods)]
public sealed record SendBackCommand(Guid Id, Guid SupplierId, Guid LocationId, List<SendBackLine>? Lines, decimal? Credit = null, string? Note = null)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"supplier-return:{Id}";
}

internal sealed class SendBackCommandHandler(
    ISupplierRepository suppliers, StockKeeper keeper, IInventory inventory, ICatalog catalog, ICurrentActor currentActor, Currency currency, TimeProvider clock)
    : ICommandHandler<SendBackCommand, SaveOutcome>
{
    private const int MaxLines = 200;

    public async Task<Result<SaveOutcome>> HandleAsync(SendBackCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var note = checks.OptionalText(command.Note, "note", "Note", 500);
        if (command.Credit is not null)
        {
            currency.CheckUnitAmount(checks, command.Credit, "credit", "The amount");
        }

        var lines = checks.Items(command.Lines, "lines").Take(MaxLines + 1).Select(l => l with { Serial = l.Serial is null ? null : SerialNumber.Clean(l.Serial) }).ToList();
        checks.That(lines.Count is > 0 and <= MaxLines, "lines", $"Choose 1 to {MaxLines} products.");
        checks.That(lines.DistinctBy(l => (l.VariantId, l.Serial, l.BatchId)).Count() == lines.Count, "lines", "A product appears twice.");
        foreach (var (index, line) in lines.Index())
        {
            if (line.Serial is null)
            {
                Quantity.Check(checks, line.Quantity, $"lines.{index}.quantity");
            }
            else
            {
                checks.That(SerialNumber.IsValid(line.Serial), $"lines.{index}.serial", "This is not a serial number.");
            }
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        var fingerprint = RequestFingerprint.Of(new
        {
            command.SupplierId, command.LocationId, Lines = lines.OrderBy(l => l.VariantId).ThenBy(l => l.Serial, StringComparer.Ordinal).ThenBy(l => l.BatchId), command.Credit, note,
        });
        if (await suppliers.FindReturnAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        if (await suppliers.FindAsync(command.SupplierId, ct) is null)
        {
            return SupplierErrors.NotChosen;
        }

        var variants = await catalog.LockVariantsAsync([.. lines.Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        if (lines.Select(l => variants.Value[l.VariantId].CheckQuantity(l.Quantity)).FirstOrDefault(p => p is not null) is { } divided)
        {
            return divided;
        }

        if (variants.Value.Values.FirstOrDefault(v => !v.HasStock) is { } made)
        {
            return StockErrors.HasNone(made.Label);
        }

        if (lines.FirstOrDefault(l => l.BatchId is not null && !variants.Value[l.VariantId].HasBatches) is { } whole)
        {
            return StockErrors.BatchesNotUsed(variants.Value[whole.VariantId].Label);
        }

        if (lines.FirstOrDefault(l => variants.Value[l.VariantId].HasSerials != l.Serial is not null) is { } wrong)
        {
            var variant = variants.Value[wrong.VariantId];
            return variant.HasSerials ? StockErrors.SerialsRequired(variant.Label) : StockErrors.SerialsNotUsed(variant.Label);
        }

        var units = await inventory.FindUnitsAsync(command.LocationId, [.. lines.Where(l => l.Serial is not null).Select(l => new SerialNumber(l.VariantId, l.Serial!))], ct);
        if (!units.IsSuccess)
        {
            return units.Error;
        }

        var stockLines = lines.ConvertAll(l =>
        {
            var variant = variants.Value[l.VariantId];
            return l.Serial is not null && units.Value[new SerialNumber(l.VariantId, l.Serial)] is var unit
                ? new StockLine(variant, 1, unit.UnitCost, unit.Id)
                : new StockLine(variant, l.Quantity!.Value, variant.AverageCost) { BatchId = l.BatchId };
        });
        var cost = stockLines.Sum(l => currency.Round(l.Quantity * l.UnitCost));
        suppliers.Add(SupplierReturn.Create(command.Id, command.SupplierId, command.LocationId, command.Credit ?? cost, note,
            stockLines.Select(l => SupplierReturnLine.Create(l.Variant.Id, l.UnitId, l.Quantity, l.UnitCost)), currentActor.Get(), fingerprint, clock.GetUtcNow()));
        var taken = await keeper.TakeOutAsync(MovementReason.SupplierReturn, command.Id, command.LocationId, stockLines, UnitStatus.SentBack, leaveReserved: true, ct);
        return taken.IsSuccess ? SaveOutcome.Created : taken.Error;
    }
}
