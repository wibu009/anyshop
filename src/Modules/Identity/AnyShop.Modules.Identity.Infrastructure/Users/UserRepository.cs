using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Users;

internal sealed class UserRepository(AnyShopDbContext db) : IUserRepository
{
    public Task<User?> FindByEmailAsync(string email, CancellationToken ct) =>
        db.Set<User>().SingleOrDefaultAsync(u => u.Email == email, ct);

    public Task<User?> FindAsync(Guid id, CancellationToken ct) => db.Set<User>().SingleOrDefaultAsync(u => u.Id == id, ct);

    public async Task<User?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<User>([id], ct);
        if (await FindAsync(id, ct) is not { } user)
        {
            return null;
        }

        // It may have been loaded before the lock. Another request could have changed it in between.
        await db.Entry(user).ReloadAsync(ct);
        return user;
    }

    public Task<User?> FindOwnerAsync(CancellationToken ct) => db.Set<User>().SingleOrDefaultAsync(u => u.IsOwner && !u.IsSample, ct);

    public Task EndSessionsExceptAsync(Guid id, CancellationToken ct) =>
        db.Set<User>().Where(u => u.Id != id).ExecuteUpdateAsync(u => u.SetProperty(x => x.SessionVersion, x => x.SessionVersion + 1), ct);

    public void Add(User user) => db.Add(user);
}
