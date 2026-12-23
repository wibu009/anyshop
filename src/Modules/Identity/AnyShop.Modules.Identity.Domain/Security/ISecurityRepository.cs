namespace AnyShop.Modules.Identity.Domain.Security;

public interface ISecurityRepository
{
    Task<ShopSecurity> GetAsync(CancellationToken ct);
    Task<PendingChange?> FindChangeAsync(Guid id, CancellationToken ct);

    /// <summary>Locks the change until the transaction ends and loads it.</summary>
    Task<PendingChange?> LockChangeAsync(Guid id, CancellationToken ct);
    Task<Guid?> FindChangeByTokenAsync(string tokenHash, CancellationToken ct);
    Task<bool> IsWaitingAsync(ChangeKind kind, CancellationToken ct);
    Task<IReadOnlyList<Guid>> GetDueChangeIdsAsync(DateTimeOffset now, CancellationToken ct);
    void Add(ShopSecurity security);
    void Add(PendingChange change);
    void Add(Notification notification);
}
