using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipts;

/// <param name="Before">The last receipt of the previous page; the next page continues after it.</param>
[Requires(Permission.ReceiveGoods)]
public sealed record GetGoodsReceiptsQuery(Guid? Before) : IQuery<IReadOnlyList<ReceiptResponse>>;
