using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application;

internal sealed class ShopActivity(IReadDb db) : IShopActivity
{
    public Task<bool> HasStartedAsync(CancellationToken ct) => db.Query<Order>().AnyAsync(ct);
}
