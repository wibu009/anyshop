using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.GoodsReceipts;

internal sealed class GetGoodsReceiptsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/goods-receipts", async (
            Guid? before, IQueryHandler<GetGoodsReceiptsQuery, IReadOnlyList<ReceiptResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetGoodsReceiptsQuery(before), ct)).ToOk());
}
