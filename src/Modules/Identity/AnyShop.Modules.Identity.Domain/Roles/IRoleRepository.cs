namespace AnyShop.Modules.Identity.Domain.Roles;

public interface IRoleRepository
{
    Task<Role?> FindAsync(Guid id, CancellationToken ct);
    Task<bool> AnyAsync(CancellationToken ct);
    void Add(Role role);
}
