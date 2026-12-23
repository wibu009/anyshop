using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;

[Requires(Permission.ReceiveGoods)]
public sealed record GetGoodsReceiptQuery(Guid Id) : IQuery<ReceiptResponse>;
