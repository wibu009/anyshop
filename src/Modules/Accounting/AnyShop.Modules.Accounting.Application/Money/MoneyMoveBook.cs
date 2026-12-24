using AnyShop.Common.Application.Data;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Accounting.Domain;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Accounting.Application.Money;

/// <summary>What the entries mean for the accounts. The cash in a drawer is in the cash shift already.</summary>
internal sealed class MoneyMoveBook(IReadDb db, ISettings settings) : IBookSource
{
    public async Task<IReadOnlyList<BookLine>> GetAsync(DateTimeOffset from, DateTimeOffset before, CancellationToken ct)
    {
        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        var (first, end) = (calendar.DayOf(from), calendar.DayOf(before));
        var moves = await db.Query<MoneyMove>().Where(m => m.Day >= first && m.Day < end).ToListAsync(ct);
        return
        [
            .. moves.Where(m => m.BankIn != 0).Select(m => Line(m, MoneyAccounts.Bank, m.BankIn)),
            .. moves.Where(m => m.Kind == MoneyMoveKind.GatewayPayout).Select(m => Line(m, MoneyAccounts.Gateway, -m.Amount)),
            .. moves.Where(m => m.Fee != 0).Select(m => new BookLine(Book.Expenses, calendar.StartOf(m.Day), m.Document ?? "", "Fees", "Fee of the payment gateway") { Net = m.Fee }),
        ];

        BookLine Line(MoneyMove move, string account, decimal amount) => new(Book.Money, calendar.StartOf(move.Day), move.Document ?? "", KindOf(move.Kind), MoneyDesk.Describe(move))
        {
            Partner = move.Partner, Account = account, In = Math.Max(amount, 0), Out = Math.Max(-amount, 0),
        };
    }

    public async Task<IReadOnlyList<BookLine>> GetOpeningAsync(DateTimeOffset before, CancellationToken ct)
    {
        var day = (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(before);
        // Added up here, because the database does not know which account a kind belongs to. There are a few of them for each month.
        var moves = await db.Query<MoneyMove>().Where(m => m.Day < day).ToListAsync(ct);
        return
        [
            .. new[] { (MoneyAccounts.Bank, moves.Sum(m => m.BankIn)), (MoneyAccounts.Gateway, -moves.Where(m => m.Kind == MoneyMoveKind.GatewayPayout).Sum(m => m.Amount)) }
                .Where(b => b.Item2 != 0).Select(b => new BookLine(Book.Money, before, "", "Opening", "Opening balance") { Account = b.Item1, In = b.Item2 }),
        ];
    }

    private static string KindOf(MoneyMoveKind kind) => kind switch
    {
        MoneyMoveKind.CashToBank or MoneyMoveKind.BankToCash => "Transfer",
        MoneyMoveKind.GatewayPayout => "Payout",
        MoneyMoveKind.SupplierPayment or MoneyMoveKind.SupplierRefund => "Supplier",
        _ => "Owner",
    };
}
