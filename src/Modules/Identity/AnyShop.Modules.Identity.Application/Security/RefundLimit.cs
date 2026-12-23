using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Security;

internal sealed class RefundLimit(IReadDb db) : IRefundLimit
{
    public Task<decimal?> GetAsync(CancellationToken ct) => db.Query<ShopSecurity>().Select(s => s.DailyRefundLimit).SingleOrDefaultAsync(ct);
}
