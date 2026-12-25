using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Staff;

/// <summary>Finds accounts that the owner may manage: people with a role, not the owner and not the accounts of an AI.</summary>
internal sealed class StaffDesk(IUserRepository users, IReadDb db)
{
    /// <summary>Locks the account until the transaction ends, so none of its requests gets a new session in between.</summary>
    public async Task<User?> LockAsync(Guid id, CancellationToken ct) =>
        await users.LockAsync(id, ct) is { IsOwner: false, IsSample: false } user ? user : null;

    public async Task<StaffResponse> ShowAsync(User user, CancellationToken ct) =>
        StaffResponse.From(user, await db.Query<Passkey>().AnyAsync(p => p.UserId == user.Id, ct),
            await db.Query<Authenticator>().AnyAsync(a => a.UserId == user.Id, ct));
}
