using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Payments.Application.GiftCards;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Payments.Presentation.GiftCards;

internal sealed class GiftCardEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/gift-cards", async (string? lastFour, bool? withMoney, Guid? before, IQueryHandler<GetGiftCardsQuery, GiftCardsResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetGiftCardsQuery(lastFour, withMoney ?? false, before), ct)).ToOk());
        api.MapGet("/gift-cards/{id:guid}", async (Guid id, IQueryHandler<GetGiftCardQuery, GiftCardHistoryResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetGiftCardQuery(id), ct)).ToOk());
        api.MapPost("/gift-cards", async (SellGiftCardCommand command, ICommandHandler<SellGiftCardCommand, SaveOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapPost("/gift-cards/find", async (FindGiftCardQuery query, IQueryHandler<FindGiftCardQuery, GiftCardResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(query, ct)).ToOk());
        api.MapPost("/gift-cards/{id:guid}/replace", async (Guid id, ReplaceBody body, ICommandHandler<ReplaceGiftCardCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReplaceGiftCardCommand(id, body.Code, body.Reason), ct)).ToNoContent());
        api.MapPost("/gift-cards/{id:guid}/pay-out", async (Guid id, PayOutBody body, ICommandHandler<PayOutGiftCardCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new PayOutGiftCardCommand(id, body.PayoutId, body.LocationId, body.CashShiftId, body.ExpectedAmount, body.Reason), ct)).ToNoContent());
    }

    private sealed record ReplaceBody(string? Code, string? Reason);

    private sealed record PayOutBody(Guid PayoutId, Guid LocationId, Guid? CashShiftId, decimal? ExpectedAmount, string? Reason);
}
