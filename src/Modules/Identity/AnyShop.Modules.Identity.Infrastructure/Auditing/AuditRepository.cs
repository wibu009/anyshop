using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Auditing;

namespace AnyShop.Modules.Identity.Infrastructure.Auditing;

internal sealed class AuditRepository(AnyShopDbContext db) : IAuditRepository
{
    public void Add(AuditEntry entry) => db.Add(entry);
}
