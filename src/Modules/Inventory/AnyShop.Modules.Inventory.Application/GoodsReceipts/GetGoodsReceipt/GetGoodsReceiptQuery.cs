using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;

public sealed record GetGoodsReceiptQuery(Guid Id) : IQuery<ReceiptResponse>;
