using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Accounts;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Accounts;

internal sealed class ShopAccountRepository(AnyShopDbContext db, TimeProvider clock) : IShopAccountRepository
{
    public async Task<ShopAccount?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<ShopAccount>([id], ct);
        return await db.Set<ShopAccount>().SingleOrDefaultAsync(a => a.Id == id, ct);
    }

    public Task<ShopAccount?> FindByEmailAsync(string email, CancellationToken ct) => db.Set<ShopAccount>().SingleOrDefaultAsync(a => a.Email == email, ct);

    public void Add(ShopAccount account) => db.Add(account);

    public void Add(ShopAccountSession session) => db.Add(session);

    public void Add(ShopWish wish) => db.Add(wish);

    public async Task EndSessionAsync(string secretHash, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.Set<ShopAccountSession>().Where(s => s.SecretHash == secretHash || s.EndsAt < now).ExecuteDeleteAsync(ct);
    }

    public Task EndSessionsAsync(Guid accountId, CancellationToken ct) => db.Set<ShopAccountSession>().Where(s => s.AccountId == accountId).ExecuteDeleteAsync(ct);

    public Task RemoveWishesAsync(Guid accountId, IReadOnlyCollection<Guid> productIds, CancellationToken ct) =>
        db.Set<ShopWish>().Where(w => w.AccountId == accountId && productIds.Contains(w.ProductId)).ExecuteDeleteAsync(ct);

    public Task RemoveAsync(Guid id, CancellationToken ct) => db.Set<ShopAccount>().Where(a => a.Id == id).ExecuteDeleteAsync(ct);
}

internal sealed class ShopAccountConfigurations : IEntityTypeConfiguration<ShopAccount>, IEntityTypeConfiguration<ShopAccountSession>, IEntityTypeConfiguration<ShopWish>
{
    public void Configure(EntityTypeBuilder<ShopAccount> builder)
    {
        builder.ToTable("shop_accounts");
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Email).HasMaxLength(254);
        builder.HasIndex(a => a.Email).IsUnique();
        builder.Property(a => a.Name).HasMaxLength(100);
        builder.Property(a => a.Phone).HasMaxLength(20);
        builder.Property(a => a.Addresses).HasJsonColumn();
        builder.HasIndex(a => a.CustomerId).IsUnique().HasFilter("customer_id IS NOT NULL");
        builder.HasOne<Customer>().WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany<Order>().WithOne().HasForeignKey(o => o.AccountId).OnDelete(DeleteBehavior.SetNull);
    }

    public void Configure(EntityTypeBuilder<ShopAccountSession> builder)
    {
        builder.ToTable("shop_account_sessions");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.SecretHash).HasMaxLength(64);
        builder.HasIndex(s => s.SecretHash).IsUnique();
        builder.HasOne<ShopAccount>().WithMany().HasForeignKey(s => s.AccountId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<ShopWish> builder)
    {
        builder.ToTable("shop_wishes");
        builder.HasKey(w => new { w.AccountId, w.ProductId });
        builder.HasOne<ShopAccount>().WithMany().HasForeignKey(w => w.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
