using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Transfers.GetTransfers;
using AnyShop.Modules.Inventory.Application.Transfers.ReceiveTransfer;
using AnyShop.Modules.Inventory.Application.Transfers.SendGoods;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Transfers;

internal sealed class TransferEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/stock-transfers", async (bool? open, Guid? before, IQueryHandler<GetTransfersQuery, IReadOnlyList<TransferResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetTransfersQuery(open ?? false, before), ct)).ToOk());
        api.MapGet("/stock-transfers/places", async (IQueryHandler<GetPlacesQuery, IReadOnlyList<PlaceResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPlacesQuery(), ct)).ToOk());
        api.MapPost("/stock-transfers", async (SendGoodsCommand command, ICommandHandler<SendGoodsCommand, SaveOutcome> handler, CancellationToken ct) =>
            await (await handler.HandleAsync(command, ct)).ToSavedAsync(() => Task.FromResult(Result.From(new Response(command.Id))), $"/api/stock-transfers/{command.Id}"));
        api.MapPost("/stock-transfers/{id:guid}/receive", async (Guid id, ReceiveBody body, ICommandHandler<ReceiveTransferCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReceiveTransferCommand(id, body.Arrived, body.CameBack), ct)).ToNoContent());
    }

    private sealed record Response(Guid Id);

    private sealed record ReceiveBody(List<ArrivedLine>? Arrived, bool CameBack = false);
}
