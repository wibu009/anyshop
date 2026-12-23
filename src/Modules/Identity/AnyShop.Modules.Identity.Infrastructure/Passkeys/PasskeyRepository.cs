using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Passkeys;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Passkeys;

internal sealed class PasskeyRepository(AnyShopDbContext db) : IPasskeyRepository
{
    public async Task<IReadOnlyList<Passkey>> GetByUserAsync(Guid userId, CancellationToken ct) =>
        await db.Set<Passkey>().Where(p => p.UserId == userId).ToListAsync(ct);

    public Task<Passkey?> FindByCredentialAsync(byte[] credentialId, CancellationToken ct) =>
        db.Set<Passkey>().SingleOrDefaultAsync(p => p.CredentialId == credentialId, ct);

    public void Add(Passkey passkey) => db.Add(passkey);

    public void Remove(Passkey passkey) => db.Remove(passkey);
}
