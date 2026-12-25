using AnyShop.Common.Application.Data;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using AnyShop.Modules.Payments.Domain.GiftCards;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.Reports;

/// <summary>
/// All money that moved, by account: the drawers, the bank, what carriers hold, what went through a gateway and what is on gift cards. The
/// balance of the cash is always what the drawers hold.
/// </summary>
internal sealed class MoneyBook(IReadDb db) : IBookSource
{
    public async Task<IReadOnlyList<BookLine>> GetAsync(DateTimeOffset from, DateTimeOffset before, CancellationToken ct)
    {
        // An exchange moves no money.
        var payments = await db.Query<Payment>().Where(p => p.CreatedAt >= from && p.CreatedAt < before && p.Method != PaymentMethod.Exchange).ToListAsync(ct);
        var refunds = await db.Query<Refund>().Where(r => r.CreatedAt >= from && r.CreatedAt < before && r.Method != PaymentMethod.Exchange).ToListAsync(ct);
        var moves = await db.Query<CashMovement>().Where(m => m.CreatedAt >= from && m.CreatedAt < before)
            // The cash of a delivery is in the payout below, and the one of a gift card with the card.
            .Where(m => !db.Query<DeliverySettlement>().Any(s => s.Id == m.Id) && !db.Query<GiftCardMove>().Any(g => g.Id == m.Id)).ToListAsync(ct);
        // At the time of the drawer, so the days fit together also when a card is sold in the second in which a day ends.
        var cardCash = await db.Query<CashMovement>().Where(m => m.CreatedAt >= from && m.CreatedAt < before && db.Query<GiftCardMove>().Any(g => g.Id == m.Id)).ToListAsync(ct);
        var cards = await db.Query<GiftCardMove>().Where(m => m.CreatedAt >= from && m.CreatedAt < before && m.OrderId == null).ToListAsync(ct);
        var drawers = await LoadDrawersAsync(before, ct);
        var payouts = await db.Query<DeliverySettlement>().Where(s => s.CreatedAt >= from && s.CreatedAt < before).ToListAsync(ct);
        return
        [
            .. payments.Select(p => Money(p.CreatedAt, "Payment", "The customer paid", IsInNoShift(p) ? MoneyAccounts.NoShift : AccountOf(p.Method), p.Amount) with { SourceId = p.OrderId }),
            .. refunds.Select(r => Money(r.CreatedAt, "Refund", "Paid back to the customer", AccountOf(r.Method), -r.Amount) with { SourceId = r.OrderId }),
            .. moves.Select(m => Money(m.CreatedAt, m.Kind == CashMovementKind.Added ? BookKinds.CashAdded : BookKinds.CashRemoved, m.Reason, MoneyAccounts.Cash, m.Kind == CashMovementKind.Added ? m.Amount : -m.Amount)),
            // The money is there, and the shop owes the same amount. When somebody spends it, the payment of the order takes it from there.
            .. cards.SelectMany(m => new[]
            {
                Money(m.CreatedAt, "GiftCard", TextOf(m.Kind == GiftCardMoveKind.Sold), MoneyAccounts.GiftCards, -m.Amount), Money(m.CreatedAt, "GiftCard", TextOf(m.Kind == GiftCardMoveKind.Sold), MoneyAccounts.Bank, m.Amount - m.Cash),
            }).Where(l => l.In != 0 || l.Out != 0),
            .. cardCash.Select(m => Money(m.CreatedAt, "GiftCard", TextOf(m.Kind == CashMovementKind.Added), MoneyAccounts.Cash, m.Kind == CashMovementKind.Added ? m.Amount : -m.Amount)),
            .. drawers.Where(d => d.Between != 0 && d.OpenedAt >= from).Select(d => Money(d.OpenedAt, BookKinds.CashFloat,
                d.Between > 0 ? $"Put into the drawer {d.Register} before the shift" : $"Taken out of the drawer {d.Register} between two shifts", MoneyAccounts.Cash, d.Between)),
            .. drawers.Where(d => d.Difference != 0 && d.ClosedAt >= from && d.ClosedAt < before).Select(d => Money(d.ClosedAt!.Value, BookKinds.CashDifference, $"Counted difference of the drawer {d.Register}", MoneyAccounts.Cash, d.Difference)),
            .. payouts.SelectMany(s => new[]
            {
                Money(s.CreatedAt, "Payout", "Money of deliveries arrived", MoneyAccounts.Carrier, -s.Expected), Money(s.CreatedAt, "Payout", s.Note ?? "Money of deliveries arrived", s.CashShiftId is null ? MoneyAccounts.Bank : MoneyAccounts.Cash, s.Received),
            }),
            // Usually the fee of the carrier. Nobody has to write it down again.
            .. payouts.Where(s => s.Expected != s.Received).Select(s => new BookLine(Book.Expenses, s.CreatedAt, "", "Fees", s.Note ?? "Kept from the money of deliveries") { Net = s.Expected - s.Received }),
        ];
    }

    public async Task<IReadOnlyList<BookLine>> GetOpeningAsync(DateTimeOffset before, CancellationToken ct)
    {
        var balances = new Dictionary<string, decimal>();
        void Add(string account, decimal amount) => balances[account] = balances.GetValueOrDefault(account) + amount;

        foreach (var x in await db.Query<Payment>().Where(p => p.CreatedAt < before && p.Method != PaymentMethod.Exchange)
            .GroupBy(p => new { p.Method, IsInNoShift = p.Method == PaymentMethod.Cash && p.CashShiftId == null && p.CountedInShiftId == null }).Select(g => new { g.Key, Amount = g.Sum(p => p.Amount) }).ToListAsync(ct))
        {
            Add(x.Key.IsInNoShift ? MoneyAccounts.NoShift : AccountOf(x.Key.Method), x.Amount);
        }

        foreach (var x in await db.Query<Refund>().Where(r => r.CreatedAt < before && r.Method != PaymentMethod.Exchange).GroupBy(r => r.Method).Select(g => new { g.Key, Amount = g.Sum(r => r.Amount) }).ToListAsync(ct))
        {
            Add(AccountOf(x.Key), -x.Amount);
        }

        Add(MoneyAccounts.Cash, await db.Query<CashMovement>().Where(m => m.CreatedAt < before).SumAsync(m => m.Kind == CashMovementKind.Added ? m.Amount : -m.Amount, ct)
            + (await LoadDrawersAsync(before, ct)).Sum(d => d.Between + (d.ClosedAt < before ? d.Difference : 0)));
        // Their cash is in the drawers already.
        var cards = db.Query<GiftCardMove>().Where(m => m.CreatedAt < before && m.OrderId == null);
        Add(MoneyAccounts.GiftCards, -await cards.SumAsync(m => m.Amount, ct));
        Add(MoneyAccounts.Bank, await cards.SumAsync(m => m.Amount - m.Cash, ct));
        var payouts = db.Query<DeliverySettlement>().Where(s => s.CreatedAt < before);
        Add(MoneyAccounts.Carrier, -await payouts.SumAsync(s => s.Expected, ct));
        Add(MoneyAccounts.Bank, await payouts.Where(s => s.CashShiftId == null).SumAsync(s => s.Received, ct));
        return [.. balances.Where(b => b.Value != 0).Select(b => new BookLine(Book.Money, before, "", "Opening", "Opening balance") { Account = b.Key, In = b.Value })];
    }

    /// <summary>
    /// What nobody recorded as a movement: the difference between what a drawer held when it was counted and what the next
    /// shift began with, and what was missing or too much. Cash of a sale that arrived after the count is no difference.
    /// </summary>
    private async Task<IReadOnlyList<Drawer>> LoadDrawersAsync(DateTimeOffset before, CancellationToken ct)
    {
        var shifts = await db.Query<CashShift>().Where(s => s.OpenedAt < before).OrderBy(s => s.OpenedAt)
            .Select(s => new { s.Id, s.LocationId, s.Register, s.OpenedAt, s.OpeningFloat, s.ClosedAt, s.CountedCash, s.ExpectedCash }).ToListAsync(ct);
        var late = await db.Query<Payment>().Where(p => p.CountedInShiftId != null).GroupBy(p => p.CountedInShiftId!.Value).Select(g => new { g.Key, Amount = g.Sum(p => p.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, ct);
        var held = new Dictionary<(Guid, string), decimal>();
        return shifts.ConvertAll(s =>
        {
            var between = s.OpeningFloat - held.GetValueOrDefault((s.LocationId, s.Register));
            held[(s.LocationId, s.Register)] = s.CountedCash ?? 0;
            return new Drawer(s.Register, s.OpenedAt, between, s.ClosedAt, (s.CountedCash - s.ExpectedCash ?? 0) - late.GetValueOrDefault(s.Id));
        });
    }

    private static string TextOf(bool isSold) => isSold ? "Gift card sold" : "Gift card paid back";

    private static bool IsInNoShift(Payment p) => p is { Method: PaymentMethod.Cash, CashShiftId: null, CountedInShiftId: null };

    private static BookLine Money(DateTimeOffset at, string kind, string text, string account, decimal amount) =>
        new(Book.Money, at, "", kind, text) { Account = account, In = Math.Max(amount, 0), Out = Math.Max(-amount, 0) };

    private static string AccountOf(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => MoneyAccounts.Cash,
        PaymentMethod.CashOnDelivery => MoneyAccounts.Carrier,
        PaymentMethod.Gateway => MoneyAccounts.Gateway,
        PaymentMethod.GiftCard => MoneyAccounts.GiftCards,
        _ => MoneyAccounts.Bank,
    };

    private sealed record Drawer(string Register, DateTimeOffset OpenedAt, decimal Between, DateTimeOffset? ClosedAt, decimal Difference);
}
