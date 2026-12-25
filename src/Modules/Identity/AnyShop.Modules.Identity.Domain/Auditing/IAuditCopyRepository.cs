namespace AnyShop.Modules.Identity.Domain.Auditing;

public interface IAuditCopyRepository
{
    /// <summary>Makes the row if it is the first time.</summary>
    Task<AuditCopy> GetAsync(CancellationToken ct);
}
