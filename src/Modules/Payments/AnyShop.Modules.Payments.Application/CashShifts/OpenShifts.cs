using AnyShop.Common.Application.Data;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.CashShifts;

internal sealed class OpenShifts(IReadDb db) : ILocationUse
{
    public async Task<string?> FindReasonAsync(Guid locationId, CancellationToken ct) =>
        await db.Query<CashShift>().AnyAsync(s => s.LocationId == locationId && s.ClosedAt == null, ct)
            ? "A cash shift is still open at this location. Close it first."
            : null;
}
