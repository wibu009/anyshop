using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Returns;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Infrastructure.Returns;

internal sealed class ReturnRepository(AnyShopDbContext db) : IReturnRepository
{
    public Task<Return?> FindAsync(Guid id, CancellationToken ct) => db.Set<Return>().SingleOrDefaultAsync(r => r.Id == id, ct);

    public async Task<IReadOnlyCollection<Guid>> GetReturnedLineIdsAsync(Guid orderId, CancellationToken ct) =>
        await db.Set<Return>().Where(r => r.OrderId == orderId).SelectMany(r => r.Lines).Select(l => l.OrderLineId).ToListAsync(ct);

    public void Add(Return goodsReturn) => db.Add(goodsReturn);
}
