using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Repairs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Repairs;

internal sealed class OpenRepairs(IReadDb db) : IOpenRepairs
{
    public async Task<bool> AnyAsync(CancellationToken ct) =>
        await db.Query<Repair>().AnyAsync(r => r.ClosedAt == null, ct) || await db.Query<OrderLine>().AnyAsync(l => l.WarrantyMonths > 0, ct);
}
