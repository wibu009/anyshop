namespace AnyShop.Modules.Identity.Contracts;

/// <summary>
/// Records sensitive actions: who, what, when, and the values before and after. The entry is saved together with
/// the change it describes, so one never exists without the other. Never pass a secret.
/// </summary>
public interface IAuditLog
{
    void Record(AuditEvent auditEvent);
}
