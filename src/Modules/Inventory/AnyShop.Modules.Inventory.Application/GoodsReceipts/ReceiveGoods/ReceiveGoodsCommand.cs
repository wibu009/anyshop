using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;

public sealed record ReceiptLine(Guid VariantId, decimal? Quantity, decimal? UnitCost);

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
public sealed record ReceiveGoodsCommand(Guid Id, Guid LocationId, List<ReceiptLine>? Lines)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"goods-receipt:{Id}";
}
