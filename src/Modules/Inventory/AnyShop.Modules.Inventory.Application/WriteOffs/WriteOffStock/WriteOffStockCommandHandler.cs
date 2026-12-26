using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.WriteOffs;

namespace AnyShop.Modules.Inventory.Application.WriteOffs.WriteOffStock;

internal sealed class WriteOffStockCommandHandler(
    IWriteOffRepository writeOffs, WriteOffDesk desk, IInventory inventory) : ICommandHandler<WriteOffStockCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(WriteOffStockCommand command, CancellationToken ct)
    {
        var lines = command.Lines!.ConvertAll(l => l with { Serial = l.Serial is null ? null : SerialNumber.Clean(l.Serial) });
        var fingerprint = RequestFingerprint.Of(new
        {
            command.LocationId, Reason = command.Reason.ToString(), command.Note,
            Lines = lines.OrderBy(l => l.VariantId).ThenBy(l => l.Serial, StringComparer.Ordinal).ThenBy(l => l.BatchId),
        });
        if (await writeOffs.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var taken = await desk.WriteOffAsync(command.Id, command.LocationId, command.Reason!.Value, command.Note?.Trim(), lines, fingerprint, ct,
            // A piece that an order holds can break as well (rule 5.11).
            alsoReserved: true);
        return taken.IsSuccess ? SaveOutcome.Created : taken.Error;
    }
}
