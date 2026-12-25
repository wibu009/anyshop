using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application;

internal sealed class SaleHistory(IReadDb db) : ISaleHistory
{
    public Task<bool> AnyAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        db.Query<Order>().AnyAsync(o => o.Lines.Any(l => variantIds.Contains(l.VariantId)), ct);

    public Task<bool> IsOnTabAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        db.Query<Tab>().AnyAsync(t => t.ClosedAt == null && t.Lines.Any(l => variantIds.Contains(l.VariantId) && l.Quantity > l.Cancelled + l.Paid), ct);
}
