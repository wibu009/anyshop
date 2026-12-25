using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Application.Tables;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Tables;

internal sealed class TableEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        var guests = api.MapGroup("/tables/{code}").AllowAnonymous();
        guests.MapGet("", async (string code, IQueryHandler<GetTableMenuQuery, TableMenuResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetTableMenuQuery(code), ct)).ToOk()).RequireRateLimiting(RateLimits.Table);
        guests.MapGet("/requests", async (string code, Guid[]? id, IQueryHandler<GetGuestAnswersQuery, IReadOnlyList<GuestAnswerResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetGuestAnswersQuery(code, id ?? []), ct)).ToOk()).RequireRateLimiting(RateLimits.TableAnswer);
        guests.MapPost("/requests", async (string code, SendBody body, ICommandHandler<SendGuestRequestCommand, SaveOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new SendGuestRequestCommand(code, body.Id, body.ExpectedTotal, body.Lines), ct)).ToNoContent()).RequireRateLimiting(RateLimits.Table);

        api.MapGet("/table-codes", async (Guid locationId, IQueryHandler<GetTableCodesQuery, IReadOnlyList<TableCodeResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetTableCodesQuery(locationId), ct)).ToOk());
        api.MapPost("/table-codes", async (MakeTableCodesCommand command, ICommandHandler<MakeTableCodesCommand, int> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapPost("/table-codes/{id:guid}/end", async (Guid id, ICommandHandler<EndTableCodeCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new EndTableCodeCommand(id), ct)).ToNoContent());

        api.MapGet("/guest-requests", async (Guid locationId, IQueryHandler<GetWaitingGuestsQuery, IReadOnlyList<WaitingGuestsResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetWaitingGuestsQuery(locationId), ct)).ToOk());
        api.MapPost("/guest-requests/{id:guid}/accept", async (Guid id, AcceptBody body, ICommandHandler<AcceptGuestsCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new AcceptGuestsCommand(id, body.ConfirmedRules), ct)).ToNoContent());
        api.MapPost("/guest-requests/{id:guid}/refuse", async (Guid id, RefuseBody body, ICommandHandler<RefuseGuestsCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RefuseGuestsCommand(id, body.Reason), ct)).ToNoContent());
    }

    private sealed record SendBody(Guid Id, decimal? ExpectedTotal, List<GuestRequestLine>? Lines);

    private sealed record AcceptBody(List<ConfirmedRule>? ConfirmedRules);

    private sealed record RefuseBody(string? Reason);
}
