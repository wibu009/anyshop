using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain.GiftCards;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.GiftCards;

/// <summary>How much is left on the card of a customer who stands at the counter.</summary>
/// <param name="Code">In the body of the request, so it never gets into the log of a proxy.</param>
[Requires(Permission.Sell, Permission.TakeReturns, Permission.ManageOnlineOrders)]
public sealed record FindGiftCardQuery(string? Code) : IQuery<GiftCardResponse>;

public sealed record GiftCardResponse(Guid Id, string LastFour, decimal Balance, DateTimeOffset CreatedAt);

internal sealed class FindGiftCardQueryHandler(IGiftCardRepository cards) : IQueryHandler<FindGiftCardQuery, GiftCardResponse>
{
    public async Task<Result<GiftCardResponse>> HandleAsync(FindGiftCardQuery query, CancellationToken ct) =>
        GiftCardCode.Read(query.Code) is { } code && await cards.FindByCodeAsync(code.Hash, ct) is { } card
            ? new GiftCardResponse(card.Id, card.LastFour, await cards.GetBalanceAsync(card.Id, ct), card.CreatedAt)
            : GiftCardErrors.NotFound;
}

/// <summary>All cards, the newest first.</summary>
/// <param name="LastFour">The end of the code, if a customer still knows it.</param>
/// <param name="Before">The last card of the page before.</param>
[Requires(Permission.ConfirmPayments, Permission.KeepBooks)]
public sealed record GetGiftCardsQuery(string? LastFour, bool WithMoney, Guid? Before) : IQuery<GiftCardsResponse>;

/// <param name="Owed">What the shop owes on all cards together.</param>
public sealed record GiftCardsResponse(decimal Owed, IReadOnlyList<GiftCardResponse> Cards, bool HasMore);

internal sealed class GetGiftCardsQueryHandler(IReadDb db) : IQueryHandler<GetGiftCardsQuery, GiftCardsResponse>
{
    private const int Page = 50;

    public async Task<Result<GiftCardsResponse>> HandleAsync(GetGiftCardsQuery query, CancellationToken ct)
    {
        var moves = db.Query<GiftCardMove>();
        var cards = db.Query<GiftCard>();
        if (!string.IsNullOrWhiteSpace(query.LastFour))
        {
            var end = query.LastFour.Trim().ToUpperInvariant();
            cards = cards.Where(c => c.LastFour == end);
        }

        if (query.WithMoney)
        {
            cards = cards.Where(c => moves.Where(m => m.GiftCardId == c.Id).Sum(m => m.Amount) > 0);
        }

        if (query.Before is { } id && await db.Query<GiftCard>().Where(c => c.Id == id).Select(c => (DateTimeOffset?)c.CreatedAt).SingleOrDefaultAsync(ct) is { } last)
        {
            cards = cards.Where(c => c.CreatedAt < last || (c.CreatedAt == last && c.Id.CompareTo(id) < 0));
        }

        var found = await cards.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).Take(Page + 1)
            .Select(c => new GiftCardResponse(c.Id, c.LastFour, moves.Where(m => m.GiftCardId == c.Id).Sum(m => m.Amount), c.CreatedAt)).ToListAsync(ct);
        return new GiftCardsResponse(await moves.SumAsync(m => m.Amount, ct), [.. found.Take(Page)], found.Count > Page);
    }
}

/// <summary>What happened to the money on a card.</summary>
[Requires(Permission.ConfirmPayments, Permission.KeepBooks)]
public sealed record GetGiftCardQuery(Guid Id) : IQuery<GiftCardHistoryResponse>;

public sealed record GiftCardHistoryResponse(GiftCardResponse Card, IReadOnlyList<GiftCardMoveResponse> Moves);

public sealed record GiftCardMoveResponse(Guid Id, string Kind, decimal Amount, decimal Cash, Guid? OrderId, string? Reference, DateTimeOffset CreatedAt, ActorResponse Actor);

internal sealed class GetGiftCardQueryHandler(IReadDb db, IActorNames actorNames) : IQueryHandler<GetGiftCardQuery, GiftCardHistoryResponse>
{
    public async Task<Result<GiftCardHistoryResponse>> HandleAsync(GetGiftCardQuery query, CancellationToken ct)
    {
        if (await db.Query<GiftCard>().SingleOrDefaultAsync(c => c.Id == query.Id, ct) is not { } card)
        {
            return GiftCardErrors.Unknown;
        }

        var moves = await db.Query<GiftCardMove>().Where(m => m.GiftCardId == card.Id).OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).ToListAsync(ct);
        var names = await actorNames.LoadAsync(moves.Select(m => m.Actor), ct);
        return new GiftCardHistoryResponse(new GiftCardResponse(card.Id, card.LastFour, moves.Sum(m => m.Amount), card.CreatedAt),
            moves.ConvertAll(m => new GiftCardMoveResponse(m.Id, m.Kind.ToString(), m.Amount, m.Cash, m.OrderId, m.Reference, m.CreatedAt, names[m.Actor])));
    }
}
