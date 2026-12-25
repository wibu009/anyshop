using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Identity.Infrastructure.Authenticators;

internal sealed class AuthenticatorRepository(AnyShopDbContext db) : IAuthenticatorRepository
{
    public Task<Authenticator?> FindAsync(Guid userId, CancellationToken ct) => db.Set<Authenticator>().SingleOrDefaultAsync(a => a.UserId == userId, ct);

    public void Add(Authenticator authenticator) => db.Add(authenticator);

    public void Remove(Authenticator authenticator) => db.Remove(authenticator);
}

internal sealed class AuthenticatorConfiguration : IEntityTypeConfiguration<Authenticator>
{
    public void Configure(EntityTypeBuilder<Authenticator> builder)
    {
        builder.ToTable("authenticators");
        builder.HasKey(a => a.UserId);
        builder.Property(a => a.UserId).ValueGeneratedNever();
        builder.Property(a => a.SealedKey).HasMaxLength(500);
        builder.HasOne<User>().WithOne().HasForeignKey<Authenticator>(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
