namespace AnyShop.Modules.Identity.Domain.Passkeys;

public interface IPasskeyRepository
{
    Task<IReadOnlyList<Passkey>> GetByUserAsync(Guid userId, CancellationToken ct);
    Task<Passkey?> FindByCredentialAsync(byte[] credentialId, CancellationToken ct);
    void Add(Passkey passkey);
    void Remove(Passkey passkey);
}
