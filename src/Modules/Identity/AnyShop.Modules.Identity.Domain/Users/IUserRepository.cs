namespace AnyShop.Modules.Identity.Domain.Users;

public interface IUserRepository
{
    Task<User?> FindByEmailAsync(string email, CancellationToken ct);
    Task<User?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Locks the account until the transaction ends and loads it.</summary>
    Task<User?> LockAsync(Guid id, CancellationToken ct);

    /// <summary>The person who owns the shop, not the sample account of the AI.</summary>
    Task<User?> FindOwnerAsync(CancellationToken ct);

    /// <summary>Ends all sessions of everybody else. Saved with the transaction.</summary>
    Task EndSessionsExceptAsync(Guid id, CancellationToken ct);

    void Add(User user);
}
