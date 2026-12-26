using AnyShop.Modules.Orders.Domain.Tabs;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Offline;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Repairs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Orders;

/// <summary>What still has to happen at a location before it can close.</summary>
internal sealed class OpenWork(IReadDb db) : ILocationUse
{
    public async Task<string?> FindReasonAsync(Guid locationId, CancellationToken ct) =>
        // Goods that a customer has already and pays later hold nobody up: any location can take that money.
        await db.Query<Order>().AnyAsync(o => o.LocationId == locationId && o.Channel == OrderChannel.Online && o.Status == OrderStatus.Confirmed, ct)
            ? "Online orders still wait for goods from this location. Finish or cancel them first."
        : await db.Query<OfflineTill>().AnyAsync(t => t.LocationId == locationId && t.Status == TillStatus.Allowed, ct)
            ? "A till at this location may still sell without a connection. Block it on the page \"Offline sales\" first."
        : await db.Query<OfflineSale>().AnyAsync(s => s.Status == OfflineSaleStatus.Waiting && db.Query<OfflineTill>().Any(t => t.Id == s.TillId && t.LocationId == locationId), ct)
            ? "Offline sales of this location still wait for a decision. Look at them first."
        : await db.Query<Tab>().AnyAsync(t => t.LocationId == locationId && t.ClosedAt == null, ct)
            ? "Tables at this location have not paid yet. Finish their tabs first."
        : await db.Query<Repair>().AnyAsync(r => r.LocationId == locationId && r.ClosedAt == null, ct)
            ? "This location still has things of customers to repair. Give them back first."
        : null;
}
