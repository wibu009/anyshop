using AnyShop.Common.Application.Data;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Accounting.Domain;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Accounting.Application.Expenses;

/// <summary>The expenses that people wrote down.</summary>
internal sealed class ExpenseBook(IReadDb db, ISettings settings) : IBookSource
{
    public async Task<IReadOnlyList<BookLine>> GetAsync(DateTimeOffset from, DateTimeOffset before, CancellationToken ct)
    {
        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        var (first, end) = (calendar.DayOf(from), calendar.DayOf(before));
        var expenses = await db.Query<Expense>().Where(e => e.Day >= first && e.Day < end).ToListAsync(ct);
        return
        [
            // Income tax and value added tax go to the state, but they are no cost. Otherwise paying a tax would make the next one smaller.
            .. expenses.Where(e => e.Kind != ExpenseKind.PaidTaxes).Select(e => new BookLine(Book.Expenses, calendar.StartOf(e.Day), e.Document ?? "", e.Kind.ToString(), e.Text) { Partner = e.Partner, Net = e.Total - e.Tax, Tax = e.Tax, TaxRate = e.TaxRate }),
            // What came out of a drawer is in the cash shift already, and the money of the owner is not the shop's.
            .. expenses.Where(e => e.PaidFrom == PaidFrom.Bank).Select(e => new BookLine(Book.Money, calendar.StartOf(e.Day), e.Document ?? "", "Expense", e.Text)
            {
                Partner = e.Partner, Account = MoneyAccounts.Bank, In = Math.Max(-e.Total, 0), Out = Math.Max(e.Total, 0),
            }),
        ];
    }

    public async Task<IReadOnlyList<BookLine>> GetOpeningAsync(DateTimeOffset before, CancellationToken ct)
    {
        var day = (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(before);
        var paid = await db.Query<Expense>().Where(e => e.Day < day && e.PaidFrom == PaidFrom.Bank).SumAsync(e => e.Total, ct);
        return paid == 0 ? [] : [new BookLine(Book.Money, before, "", "Opening", "Opening balance") { Account = MoneyAccounts.Bank, In = -paid }];
    }
}
