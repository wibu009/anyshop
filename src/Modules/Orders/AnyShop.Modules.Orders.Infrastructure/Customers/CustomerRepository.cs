using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Infrastructure.Customers;

internal sealed class CustomerRepository(AnyShopDbContext db) : ICustomerRepository
{
    public async Task<Customer?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<Customer>([id], ct);
        return await db.Set<Customer>().SingleOrDefaultAsync(c => c.Id == id && c.RemovedAt == null, ct);
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => db.Set<Customer>().AnyAsync(c => c.Id == id, ct);

    public Task<decimal> GetDueAsync(Guid customerId, CancellationToken ct) => db.Set<Order>().Where(o => o.CustomerId == customerId).SumAsync(o => o.Due, ct);

    public async Task<IReadOnlyList<Guid>> GetUnpaidOrdersAsync(Guid customerId, CancellationToken ct) =>
        await db.Set<Order>().Where(o => o.CustomerId == customerId && o.Due > 0).OrderBy(o => o.CreatedAt).ThenBy(o => o.Id).Select(o => o.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> GetOrdersAsync(Customer customer, CancellationToken ct) =>
        await db.Set<Order>().Where(o => o.CustomerId == customer.Id || db.Set<OrderContact>().Any(c => c.OrderId == o.Id && c.PhoneKey == customer.PhoneKey))
            .OrderBy(o => o.CreatedAt).ThenBy(o => o.Id).Select(o => o.Id).ToListAsync(ct);

    public Task<CustomerPayment?> FindPaymentAsync(Guid id, CancellationToken ct) => db.Set<CustomerPayment>().SingleOrDefaultAsync(p => p.Id == id, ct);

    public void Add(Customer customer) => db.Add(customer);

    public void Add(PointMove move) => db.Add(move);

    public Task ForgetReasonsAsync(Guid customerId, CancellationToken ct) =>
        db.Set<PointMove>().Where(m => m.CustomerId == customerId && m.Reason != null).ExecuteUpdateAsync(update => update.SetProperty(m => m.Reason, (string?)null), ct);

    public void Add(CustomerPayment payment) => db.Add(payment);
}
