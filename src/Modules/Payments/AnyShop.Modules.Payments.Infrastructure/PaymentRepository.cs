using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Infrastructure;

internal sealed class PaymentRepository(AnyShopDbContext db) : IPaymentRepository
{
    public async Task<OrderAccount> LockAccountAsync(Guid orderId, CancellationToken ct)
    {
        var payments = await db.Set<Payment>().AsNoTracking().Where(p => p.OrderId == orderId).ToListAsync(ct);
        await db.LockRowsAsync<Payment>([.. payments.Select(p => p.Id)], ct);

        // Payments never change, but refunds may have been added while this waited for the lock.
        var refunds = await db.Set<Refund>().AsNoTracking().Where(r => r.OrderId == orderId).ToListAsync(ct);
        return new OrderAccount(orderId, payments, refunds);
    }

    public Task<Payment?> FindAsync(Guid id, CancellationToken ct) => db.Set<Payment>().SingleOrDefaultAsync(p => p.Id == id, ct);

    public void Add(Payment payment) => db.Add(payment);

    public void Add(Refund refund) => db.Add(refund);
}
