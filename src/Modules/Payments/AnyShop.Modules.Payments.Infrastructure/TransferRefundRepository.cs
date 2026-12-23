using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Infrastructure;

internal sealed class TransferRefundRepository(AnyShopDbContext db) : ITransferRefundRepository
{
    public Task<RefundRequest?> FindAsync(Guid id, CancellationToken ct) => db.Set<RefundRequest>().SingleOrDefaultAsync(r => r.Id == id, ct);

    public async Task<IReadOnlyList<RefundRequest>> GetByOrderAsync(Guid orderId, CancellationToken ct) =>
        await db.Set<RefundRequest>().Where(r => r.OrderId == orderId).ToListAsync(ct);

    public void Add(RefundRequest request) => db.Add(request);
}
