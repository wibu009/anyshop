using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.Gateways;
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
        var onItsWay = await db.Set<GatewayRefund>().Where(r => r.OrderId == orderId && r.Status == GatewayRefundStatus.Waiting).SumAsync(r => r.Amount, ct);
        return new OrderAccount(orderId, payments, refunds, onItsWay);
    }

    public Task<Payment?> FindAsync(Guid id, CancellationToken ct) => db.Set<Payment>().SingleOrDefaultAsync(p => p.Id == id, ct);

    public Task<TransferReference?> FindReferenceAsync(Guid paymentId, CancellationToken ct) =>
        db.Set<TransferReference>().SingleOrDefaultAsync(r => r.PaymentId == paymentId, ct);

    public Task ForgetReferencesAsync(Guid orderId, CancellationToken ct) =>
        db.Set<TransferReference>().Where(r => db.Set<Payment>().Any(p => p.Id == r.PaymentId && p.OrderId == orderId)).ExecuteDeleteAsync(ct);

    public void Add(TransferReference reference) => db.Add(reference);

    public void Add(Payment payment) => db.Add(payment);

    public void Add(Refund refund) => db.Add(refund);
}
