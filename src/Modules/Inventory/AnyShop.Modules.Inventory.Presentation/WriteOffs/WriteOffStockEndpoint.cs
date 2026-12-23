using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.WriteOffs.WriteOffStock;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.WriteOffs;

internal sealed class WriteOffStockEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/stock-write-offs", async (
            WriteOffStockCommand command, ICommandHandler<WriteOffStockCommand, SaveOutcome> handler, CancellationToken ct) =>
            await (await handler.HandleAsync(command, ct)).ToSavedAsync(
                () => Task.FromResult(Result.From(new Response(command.Id))), $"/api/stock-write-offs/{command.Id}"));

    private sealed record Response(Guid Id);
}
