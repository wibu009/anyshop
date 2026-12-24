using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Infrastructure.Orders;

internal sealed class OrderRepository(AnyShopDbContext db) : IOrderRepository
{
    public Task<Order?> FindAsync(Guid id, CancellationToken ct) => db.Set<Order>().SingleOrDefaultAsync(o => o.Id == id, ct);

    public async Task<Order?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<Order>([id], ct);
        return await db.Set<Order>().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct);
    }

    public async Task<string> NextNumberAsync(string prefix, CancellationToken ct)
    {
        // LINQ has no way to read a sequence.
        var next = await db.Database.SqlQuery<long>($"SELECT nextval('order_numbers') AS \"Value\"").SingleAsync(ct);
        return $"{prefix}-{next:D6}";
    }

    public Task<bool> IsNumberTakenAsync(string number, CancellationToken ct) => db.Set<Order>().AnyAsync(o => o.Number == number, ct);

    public void Add(Order order) => db.Add(order);
}
