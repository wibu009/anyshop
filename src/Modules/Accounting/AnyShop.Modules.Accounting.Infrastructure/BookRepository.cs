using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Accounting.Domain;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Accounting.Infrastructure;

internal sealed class BookRepository(AnyShopDbContext db) : IBookRepository
{
    public Task<Expense?> FindExpenseAsync(Guid id, CancellationToken ct) => db.Set<Expense>().SingleOrDefaultAsync(e => e.Id == id, ct);

    public Task<bool> IsReversedAsync(Guid expenseId, CancellationToken ct) => db.Set<Expense>().AnyAsync(e => e.ReversesId == expenseId, ct);

    public Task<MoneyMove?> FindMoveAsync(Guid id, CancellationToken ct) => db.Set<MoneyMove>().SingleOrDefaultAsync(m => m.Id == id, ct);

    public Task<bool> IsMoveReversedAsync(Guid moveId, CancellationToken ct) => db.Set<MoneyMove>().AnyAsync(m => m.ReversesId == moveId, ct);

    public Task<ClosedPeriod?> FindPeriodAsync(Guid id, CancellationToken ct) => db.Set<ClosedPeriod>().SingleOrDefaultAsync(p => p.Id == id, ct);

    public Task<ClosedPeriod?> FindClosedAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        db.Set<ClosedPeriod>().Where(p => p.OpenedAt == null && p.From <= to && p.To >= from).OrderBy(p => p.From).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<ClosedPeriod>> ListClosedAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        await db.Set<ClosedPeriod>().AsNoTracking().Where(p => p.OpenedAt == null && p.From <= to && p.To >= from).OrderBy(p => p.From).ToListAsync(ct);

    public void Add(Expense expense) => db.Add(expense);

    public void Add(MoneyMove move) => db.Add(move);

    public void Add(ClosedPeriod period) => db.Add(period);
}
