using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.Suppliers;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;

public sealed record ReceiptLineResponse(Guid VariantId, decimal Quantity, decimal UnitCost);

public sealed record ReceiptResponse(
    Guid Id, Guid LocationId, DateTimeOffset CreatedAt, ActorResponse Actor, IReadOnlyList<ReceiptLineResponse> Lines, string? Supplier,
    string? SupplierReference);
