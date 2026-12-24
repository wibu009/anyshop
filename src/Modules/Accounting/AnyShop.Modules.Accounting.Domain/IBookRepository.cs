namespace AnyShop.Modules.Accounting.Domain;

public interface IBookRepository
{
    Task<Expense?> FindExpenseAsync(Guid id, CancellationToken ct);
    Task<bool> IsReversedAsync(Guid expenseId, CancellationToken ct);
    Task<MoneyMove?> FindMoveAsync(Guid id, CancellationToken ct);
    Task<bool> IsMoveReversedAsync(Guid moveId, CancellationToken ct);
    Task<ClosedPeriod?> FindPeriodAsync(Guid id, CancellationToken ct);

    /// <returns>A closed period that has one of these days.</returns>
    Task<ClosedPeriod?> FindClosedAsync(DateOnly from, DateOnly to, CancellationToken ct);

    /// <returns>All of them, the oldest first.</returns>
    Task<IReadOnlyList<ClosedPeriod>> ListClosedAsync(DateOnly from, DateOnly to, CancellationToken ct);
    void Add(Expense expense);
    void Add(MoneyMove move);
    void Add(ClosedPeriod period);
}
