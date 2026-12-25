using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Security;

/// <summary>What this server knows. There is one for all requests.</summary>
internal sealed class EmergencyMemory
{
    /// <summary>Until somebody has looked, work that can wait does wait.</summary>
    public volatile bool WasStopped = true;
}

internal sealed class Emergency(IReadDb db, EmergencyMemory memory) : IEmergency
{
    public bool WasStopped => memory.WasStopped;

    public async Task<bool> IsStoppedAsync(CancellationToken ct) => memory.WasStopped = await db.Query<ShopSecurity>().AnyAsync(s => s.StoppedAt != null, ct);
}
