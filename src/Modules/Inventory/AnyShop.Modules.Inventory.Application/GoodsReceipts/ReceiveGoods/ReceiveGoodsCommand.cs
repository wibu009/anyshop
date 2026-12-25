using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;

/// <param name="Quantity">Can be left out if there are serial numbers.</param>
/// <param name="Serials">One for each piece, only for products that are counted by serial number.</param>
/// <param name="TotalCost">What the whole line cost, instead of the cost of one piece. For goods in grams or milliliters.</param>
/// <param name="Batch">What is printed on the box, only for products with batches. It can be missing.</param>
/// <param name="ExpiresOn">The last day on which the goods may be sold. Every product with batches needs it.</param>
/// <param name="Price">Only for pieces with serial numbers that have another price than their product, such as used phones.</param>
public sealed record ReceiptLine(
    Guid VariantId, decimal? Quantity, decimal? UnitCost, List<string>? Serials = null, decimal? Price = null, decimal? TotalCost = null,
    string? Batch = null, DateOnly? ExpiresOn = null)
{
    /// <summary>What one piece cost. A gram of sugar costs less than the smallest coin, so it is finer than an amount of money.</summary>
    internal decimal CostOfOne => TotalCost is { } total ? AnyShop.Common.Domain.UnitCost.Round(total / Quantity!.Value) : UnitCost!.Value;
}

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="PaidFrom">How the supplier got the money. Without it, nobody knows, and the receipt is no debt.</param>
/// <param name="CashShiftId">The drawer, if it was paid from one.</param>
[Requires(Permission.ReceiveGoods)]
public sealed record ReceiveGoodsCommand(
    Guid Id, Guid LocationId, List<ReceiptLine>? Lines, Guid? SupplierId = null, string? SupplierReference = null, ReceiptPayment? PaidFrom = null,
    Guid? CashShiftId = null)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"goods-receipt:{Id}";
}
