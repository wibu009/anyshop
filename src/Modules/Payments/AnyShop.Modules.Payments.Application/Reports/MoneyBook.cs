using AnyShop.Common.Application.Data;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.Reports;

/// <summary>All money that moved, by account: the drawers, the bank, what carriers hold and what went through a gateway.</summary>
internal sealed class MoneyBook(IReadDb db) : IBookSource
{
    public async Task<IReadOnlyList<BookLine>> GetAsync(DateTimeOffset from, DateTimeOffset before, CancellationToken ct)
    {
        // An exchange moves no money.
        var payments = await db.Query<Payment>().Where(p => p.CreatedAt >= from && p.CreatedAt < before && p.Method != PaymentMethod.Exchange).ToListAsync(ct);
        var refunds = await db.Query<Refund>().Where(r => r.CreatedAt >= from && r.CreatedAt < before && r.Method != PaymentMethod.Exchange).ToListAsync(ct);
        var moves = await db.Query<CashMovement>().Where(m => m.CreatedAt >= from && m.CreatedAt < before).ToListAsync(ct);
        var shifts = await db.Query<CashShift>().Where(s => s.ClosedAt >= from && s.ClosedAt < before && s.CountedCash != s.ExpectedCash).ToListAsync(ct);
        var payouts = await db.Query<DeliverySettlement>().Where(s => s.CreatedAt >= from && s.CreatedAt < before).ToListAsync(ct);
        return
        [
            .. payments.Select(p => Money(p.CreatedAt, "Payment", "The customer paid", AccountOf(p.Method), p.Amount) with { SourceId = p.OrderId }),
            .. refunds.Select(r => Money(r.CreatedAt, "Refund", "Paid back to the customer", AccountOf(r.Method), -r.Amount) with { SourceId = r.OrderId }),
            .. moves.Select(m => Money(m.CreatedAt, m.Kind == CashMovementKind.Added ? "CashAdded" : "CashRemoved", m.Reason, MoneyAccounts.Cash, m.Kind == CashMovementKind.Added ? m.Amount : -m.Amount)),
            .. shifts.Select(s => Money(s.ClosedAt!.Value, "CashDifference", $"Counted difference of the drawer {s.Register}", MoneyAccounts.Cash, s.Difference!.Value)),
            .. payouts.SelectMany(s => new[]
            {
                Money(s.CreatedAt, "Payout", "The carrier paid out", MoneyAccounts.Carrier, -s.Expected), Money(s.CreatedAt, "Payout", s.Note ?? "The carrier paid out", MoneyAccounts.Bank, s.Received),
            }),
            // Usually the fee of the carrier. Nobody has to write it down again.
            .. payouts.Where(s => s.Expected != s.Received).Select(s => new BookLine(Book.Expenses, s.CreatedAt, "", "Fees", s.Note ?? "Kept by the carrier") { Net = s.Expected - s.Received }),
        ];
    }

    public async Task<IReadOnlyList<BookLine>> GetOpeningAsync(DateTimeOffset before, CancellationToken ct)
    {
        var balances = new Dictionary<string, decimal>();
        void Add(string account, decimal amount) => balances[account] = balances.GetValueOrDefault(account) + amount;

        foreach (var x in await db.Query<Payment>().Where(p => p.CreatedAt < before && p.Method != PaymentMethod.Exchange).GroupBy(p => p.Method).Select(g => new { g.Key, Amount = g.Sum(p => p.Amount) }).ToListAsync(ct))
        {
            Add(AccountOf(x.Key), x.Amount);
        }

        foreach (var x in await db.Query<Refund>().Where(r => r.CreatedAt < before && r.Method != PaymentMethod.Exchange).GroupBy(r => r.Method).Select(g => new { g.Key, Amount = g.Sum(r => r.Amount) }).ToListAsync(ct))
        {
            Add(AccountOf(x.Key), -x.Amount);
        }

        Add(MoneyAccounts.Cash, await db.Query<CashMovement>().Where(m => m.CreatedAt < before).SumAsync(m => m.Kind == CashMovementKind.Added ? m.Amount : -m.Amount, ct)
            + (await db.Query<CashShift>().Where(s => s.ClosedAt < before).SumAsync(s => s.CountedCash - s.ExpectedCash, ct) ?? 0));
        var payouts = db.Query<DeliverySettlement>().Where(s => s.CreatedAt < before);
        Add(MoneyAccounts.Carrier, -await payouts.SumAsync(s => s.Expected, ct));
        Add(MoneyAccounts.Bank, await payouts.SumAsync(s => s.Received, ct));
        return [.. balances.Where(b => b.Value != 0).Select(b => new BookLine(Book.Money, before, "", "Opening", "Opening balance") { Account = b.Key, In = b.Value })];
    }

    private static BookLine Money(DateTimeOffset at, string kind, string text, string account, decimal amount) =>
        new(Book.Money, at, "", kind, text) { Account = account, In = Math.Max(amount, 0), Out = Math.Max(-amount, 0) };

    private static string AccountOf(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => MoneyAccounts.Cash,
        PaymentMethod.CashOnDelivery => MoneyAccounts.Carrier,
        PaymentMethod.Gateway => MoneyAccounts.Gateway,
        _ => MoneyAccounts.Bank,
    };
}
