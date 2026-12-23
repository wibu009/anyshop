namespace AnyShop.Modules.Identity.Domain.Auditing;

public interface IAuditRepository
{
    void Add(AuditEntry entry);
}
