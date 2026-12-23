namespace AnyShop.Modules.Identity.Domain.Users;

public interface IUserRepository
{
    Task<User?> FindByEmailAsync(string email, CancellationToken ct);
    Task<bool> AnyOwnerAsync(CancellationToken ct);
    void Add(User user);
}
