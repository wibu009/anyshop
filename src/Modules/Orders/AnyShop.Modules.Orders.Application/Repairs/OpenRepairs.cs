using AnyShop.Common.Application.Data;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Repairs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Repairs;

internal sealed class OpenRepairs(IReadDb db) : IOpenRepairs
{
    public Task<bool> AnyAsync(CancellationToken ct) => db.Query<Repair>().AnyAsync(r => r.ClosedAt == null, ct);
}
