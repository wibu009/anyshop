using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Inventory.Domain.WriteOffs;

namespace AnyShop.Modules.Inventory.Application.WriteOffs.WriteOffStock;

/// <param name="BatchId">Which batch, only for products with batches. Without it, what expires first.</param>
/// <param name="Serial">Only for products that are counted by serial number. Then the quantity can be left out.</param>
public sealed record WriteOffLine(Guid VariantId, decimal? Quantity, string? Serial = null, Guid? BatchId = null);

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
[Requires(Permission.AdjustStock)]
public sealed record WriteOffStockCommand(Guid Id, Guid LocationId, WriteOffReason? Reason, string? Note, List<WriteOffLine>? Lines)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"write-off:{Id}";
}
