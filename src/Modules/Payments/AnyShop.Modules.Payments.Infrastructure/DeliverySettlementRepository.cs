using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Infrastructure;

internal sealed class DeliverySettlementRepository(AnyShopDbContext db) : IDeliverySettlementRepository
{
    public Task<DeliverySettlement?> FindAsync(Guid id, CancellationToken ct) =>
        db.Set<DeliverySettlement>().SingleOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<Payment>> GetOwedAsync(IReadOnlyCollection<Guid> paymentIds, CancellationToken ct) =>
        await db.Set<Payment>().AsNoTracking()
            .Where(p => paymentIds.Contains(p.Id) && p.Method == PaymentMethod.CashOnDelivery
                && !db.Set<SettledPayment>().Any(s => s.PaymentId == p.Id))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Refund>> GetOwedRefundsAsync(IReadOnlyCollection<Guid> refundIds, CancellationToken ct) =>
        await db.Set<Refund>().AsNoTracking()
            .Where(r => refundIds.Contains(r.Id) && r.Method == PaymentMethod.CashOnDelivery && !db.Set<SettledRefund>().Any(s => s.RefundId == r.Id)).ToListAsync(ct);

    public void Add(DeliverySettlement settlement) => db.Add(settlement);
}
