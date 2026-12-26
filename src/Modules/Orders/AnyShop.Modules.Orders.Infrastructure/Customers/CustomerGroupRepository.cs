using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Customers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Infrastructure.Customers;

internal sealed class CustomerGroupRepository(AnyShopDbContext db) : ICustomerGroupRepository
{
    public Task<CustomerGroup?> FindAsync(Guid id, CancellationToken ct) => db.Set<CustomerGroup>().SingleOrDefaultAsync(g => g.Id == id, ct);

    public void Add(CustomerGroup group) => db.Add(group);

    public void Remove(CustomerGroup group) => db.Remove(group);
}
