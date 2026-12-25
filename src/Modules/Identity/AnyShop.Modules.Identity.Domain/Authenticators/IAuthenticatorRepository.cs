namespace AnyShop.Modules.Identity.Domain.Authenticators;

public interface IAuthenticatorRepository
{
    /// <summary>The current one, also if another request changed it since. Lock the account first.</summary>
    Task<Authenticator?> FindAsync(Guid userId, CancellationToken ct);
    void Add(Authenticator authenticator);
    void Remove(Authenticator authenticator);
}
