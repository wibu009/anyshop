using AnyShop.Common.Application.Data;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online;

internal static class TrackedOrders
{
    /// <summary>The order that a customer's link opens, or null.</summary>
    public static async Task<Guid?> FindIdAsync(IReadDb db, string? token, CancellationToken ct)
    {
        if (!TrackingToken.IsValid(token))
        {
            return null;
        }

        var hash = TrackingToken.Hash(token!);
        return await db.Query<Order>().Where(o => o.TrackingHash == hash || o.AccountTrackingHashes.Contains(hash) || o.FoundTrackingHash == hash).Select(o => (Guid?)o.Id).SingleOrDefaultAsync(ct);
    }
}
