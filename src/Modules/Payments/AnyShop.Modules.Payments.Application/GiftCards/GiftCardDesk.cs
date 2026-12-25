using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.GiftCards;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.GiftCards;

/// <summary>A part of the money of an order that belongs to a card.</summary>
internal sealed record CardMoney(Guid CardId, decimal Amount);

/// <summary>Takes money from cards and puts it back.</summary>
internal sealed class GiftCardDesk(IGiftCardRepository cards, IReadDb db)
{
    /// <summary>Finds the cards of a payment and locks them all in one step, so two tills never wait for each other in a circle.</summary>
    public async Task<Result<IReadOnlyList<(GiftCard Card, decimal Amount)>>> TakeAsync(IReadOnlyList<GiftCardPart> parts, CancellationToken ct)
    {
        var found = new List<(GiftCard Card, decimal Amount)>();
        foreach (var part in parts)
        {
            if (GiftCardCode.Read(part.Code) is not { } code || await cards.FindByCodeAsync(code.Hash, ct) is not { } card)
            {
                return GiftCardErrors.NotFound;
            }

            found.Add((card, part.Amount));
        }

        await cards.LockAsync([.. found.Select(f => f.Card.Id)], ct);
        foreach (var (card, amount) in found)
        {
            if (await cards.GetBalanceAsync(card.Id, ct) is var left && left < amount)
            {
                return GiftCardErrors.NotEnough(card.LastFour, left);
            }
        }

        return found;
    }

    /// <summary>
    /// What goes back to cards before anybody gets money for this order. Otherwise a card could be turned into cash by buying
    /// something and bringing it back (rule 6.6).
    /// </summary>
    public async Task<IReadOnlyList<CardMoney>> GetBoundAsync(Guid orderId, CancellationToken ct) => (await FollowAsync(orderId, ct)).Left;

    /// <summary>What cards ever paid into this order, also with goods of another order. Nobody gets that as cash.</summary>
    public async Task<decimal> GetReceivedAsync(Guid orderId, CancellationToken ct) => (await FollowAsync(orderId, ct)).Received;

    /// <summary>Takes an amount out of the first cards.</summary>
    /// <returns>What was taken. Less than the amount if there is not that much.</returns>
    public static List<CardMoney> TakeFirst(List<CardMoney> pool, decimal amount)
    {
        var taken = new List<CardMoney>();
        while (amount > 0 && pool.Count > 0)
        {
            var part = Math.Min(amount, pool[0].Amount);
            taken.Add(pool[0] with { Amount = part });
            amount -= part;
            if (part == pool[0].Amount)
            {
                pool.RemoveAt(0);
            }
            else
            {
                pool[0] = pool[0] with { Amount = pool[0].Amount - part };
            }
        }

        return taken;
    }

    /// <summary>Goes through what happened to the money of an order, also when goods of another order paid for it.</summary>
    /// <returns>What is left, what went on to other orders with an exchange, and what came in altogether.</returns>
    private async Task<(List<CardMoney> Left, Dictionary<Guid, List<CardMoney>> Passed, decimal Received)> FollowAsync(Guid orderId, CancellationToken ct)
    {
        var moves = await db.Query<GiftCardMove>().Where(m => m.OrderId == orderId).OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).ToListAsync(ct);
        var pool = moves.Where(m => m.Kind == GiftCardMoveKind.Spent).Select(m => new CardMoney(m.GiftCardId, -m.Amount)).ToList();
        // An exchange gives its ID to the return and to the new order.
        if (await db.Query<Refund>().Where(r => r.ReturnId == orderId && r.Method == PaymentMethod.Exchange).Select(r => (Guid?)r.OrderId).FirstOrDefaultAsync(ct) is { } before)
        {
            pool.AddRange((await FollowAsync(before, ct)).Passed.GetValueOrDefault(orderId, []));
        }

        var received = pool.Sum(c => c.Amount);
        var passed = new Dictionary<Guid, List<CardMoney>>();
        var refunds = pool.Count == 0 ? [] : await db.Query<Refund>().Where(r => r.OrderId == orderId).OrderBy(r => r.CreatedAt).ThenBy(r => r.Id).ToListAsync(ct);
        foreach (var refund in refunds)
        {
            if (refund.Method == PaymentMethod.Exchange && refund.ReturnId is { } next)
            {
                passed[next] = TakeFirst(pool, refund.Amount);
            }
            else if (refund.Method == PaymentMethod.GiftCard && moves.Find(m => m.Id == refund.Id) is { } back)
            {
                var own = pool.Where(c => c.CardId == back.GiftCardId).ToList();
                pool.RemoveAll(c => c.CardId == back.GiftCardId);
                TakeFirst(own, refund.Amount);
                pool.InsertRange(0, own);
            }
        }

        return (pool, passed, received);
    }
}

/// <summary>What the shop owes to everybody with a card.</summary>
internal sealed class GiftCardDebt(IReadDb db) : IOpenDebts, IOpenGiftCards
{
    public async Task<bool> AnyAsync(CancellationToken ct) => await db.Query<GiftCardMove>().SumAsync(m => m.Amount, ct) > 0;

    public async Task<OpenDebt> GetAsync(CancellationToken ct) => new("ShopOwesGiftCards", await db.Query<GiftCardMove>().SumAsync(m => m.Amount, ct));
}
