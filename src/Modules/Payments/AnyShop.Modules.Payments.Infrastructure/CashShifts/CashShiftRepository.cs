using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Infrastructure.CashShifts;

internal sealed class CashShiftRepository(AnyShopDbContext db) : ICashShiftRepository
{
    public Task<CashShift?> FindAsync(Guid id, CancellationToken ct) => db.Set<CashShift>().SingleOrDefaultAsync(s => s.Id == id, ct);

    public async Task<CashShift?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<CashShift>([id], ct);
        return await FindAsync(id, ct);
    }

    public async Task<CashShift?> KeepOpenAsync(Guid id, CancellationToken ct)
    {
        await db.ShareRowsAsync<CashShift>([id], ct);
        return await FindAsync(id, ct);
    }

    public async Task<IReadOnlyList<Guid>> GetOpenIdsAsync(Guid locationId, CancellationToken ct) =>
        await db.Set<CashShift>().Where(s => s.LocationId == locationId && s.ClosedAt == null).Select(s => s.Id).ToListAsync(ct);

    public async Task<CashFlow> GetCashFlowAsync(CashShift shift, CancellationToken ct)
    {
        var moved = await db.Set<CashMovement>().Where(m => m.CashShiftId == shift.Id).GroupBy(m => m.Kind)
            .Select(g => new { g.Key, Amount = g.Sum(m => m.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, ct);
        return new CashFlow(shift.OpeningFloat,
            await db.Set<Payment>().Where(p => p.CashShiftId == shift.Id && p.Method == PaymentMethod.Cash).SumAsync(p => p.Amount, ct),
            await db.Set<Refund>().Where(r => r.CashShiftId == shift.Id).SumAsync(r => r.Amount, ct),
            moved.GetValueOrDefault(CashMovementKind.Added), moved.GetValueOrDefault(CashMovementKind.Removed));
    }

    public Task<CashMovement?> FindMovementAsync(Guid id, CancellationToken ct) =>
        db.Set<CashMovement>().SingleOrDefaultAsync(m => m.Id == id, ct);

    public void Add(CashShift shift) => db.Add(shift);

    public void Add(CashMovement movement) => db.Add(movement);
}
