using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.GoodsReceipts;

internal sealed class ReceiveGoodsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/goods-receipts", async (
            ReceiveGoodsCommand command, ICommandHandler<ReceiveGoodsCommand, SaveOutcome> handler,
            IQueryHandler<GetGoodsReceiptQuery, ReceiptResponse> receipts, CancellationToken ct) =>
            await (await handler.HandleAsync(command, ct)).ToSavedAsync(
                () => receipts.HandleAsync(new GetGoodsReceiptQuery(command.Id), ct), $"/api/goods-receipts/{command.Id}"));
}
