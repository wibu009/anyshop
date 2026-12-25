using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Tabs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Tabs;

internal sealed class TabEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/tabs", async (Guid locationId, IQueryHandler<GetTabsQuery, IReadOnlyList<TabResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetTabsQuery(locationId), ct)).ToOk());
        api.MapPost("/tabs/rounds", async (AddToTabCommand command, ICommandHandler<AddToTabCommand, SaveOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapPost("/tabs/{id:guid}/cancel-line", async (Guid id, CancelLineBody body, ICommandHandler<CancelTabLineCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CancelTabLineCommand(id, body.LineId, body.Quantity, body.Open, body.Reason), ct)).ToNoContent());
        api.MapPost("/tabs/{id:guid}/name", async (Guid id, NameBody body, ICommandHandler<RenameTabCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RenameTabCommand(id, body.Name), ct)).ToNoContent());
    }

    private sealed record CancelLineBody(Guid LineId, decimal? Quantity, decimal? Open, string? Reason);

    private sealed record NameBody(string? Name);
}
