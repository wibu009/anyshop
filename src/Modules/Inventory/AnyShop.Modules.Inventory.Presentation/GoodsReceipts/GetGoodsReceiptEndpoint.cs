using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.GoodsReceipts;

internal sealed class GetGoodsReceiptEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/goods-receipts/{id:guid}", async (
            Guid id, IQueryHandler<GetGoodsReceiptQuery, ReceiptResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetGoodsReceiptQuery(id), ct)).ToOk());
}
