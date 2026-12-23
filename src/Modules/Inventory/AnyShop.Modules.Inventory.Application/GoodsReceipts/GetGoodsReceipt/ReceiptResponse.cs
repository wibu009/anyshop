using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;

public sealed record ReceiptLineResponse(Guid VariantId, decimal Quantity, decimal UnitCost);

public sealed record ReceiptResponse(
    Guid Id, Guid LocationId, DateTimeOffset CreatedAt, ActorResponse Actor, IReadOnlyList<ReceiptLineResponse> Lines);
