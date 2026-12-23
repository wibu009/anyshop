using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Users;

internal sealed class UserRepository(AnyShopDbContext db) : IUserRepository
{
    public Task<User?> FindByEmailAsync(string email, CancellationToken ct) =>
        db.Set<User>().SingleOrDefaultAsync(u => u.Email == email, ct);

    public Task<bool> AnyOwnerAsync(CancellationToken ct) => db.Set<User>().AnyAsync(u => !u.IsSample, ct);

    public void Add(User user) => db.Add(user);
}
