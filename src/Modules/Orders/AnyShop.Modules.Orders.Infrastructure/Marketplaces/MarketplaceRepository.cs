using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Marketplaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Marketplaces;

internal sealed class MarketplaceRepository(AnyShopDbContext db) : IMarketplaceRepository
{
    public async Task<MarketplaceShop?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<MarketplaceShop>([id], ct);
        return await db.Set<MarketplaceShop>().SingleOrDefaultAsync(s => s.Id == id, ct);
    }

    public Task<MarketplaceShop?> FindRemovedAsync(MarketplaceShop shop, CancellationToken ct) => db.Set<MarketplaceShop>()
        .Where(s => s.Provider == shop.Provider && s.Environment == shop.Environment && s.ShopNumber == shop.ShopNumber && s.RemovedAt != null).OrderByDescending(s => s.RemovedAt).FirstOrDefaultAsync(ct);

    public async Task MoveAsync(Guid fromShopId, Guid toShopId, bool alsoOrders, CancellationToken ct)
    {
        await db.Set<MarketplaceListing>().Where(l => l.ShopId == fromShopId).ExecuteUpdateAsync(update => update.SetProperty(l => l.ShopId, toShopId), ct);
        if (alsoOrders)
        {
            await db.Set<MarketplaceOrder>().Where(o => o.ShopId == fromShopId).ExecuteUpdateAsync(update => update.SetProperty(o => o.ShopId, toShopId), ct);
        }
    }

    public async Task<IReadOnlyList<MarketplaceListing>> GetListingsAsync(Guid shopId, IReadOnlyCollection<string> itemIds, CancellationToken ct) =>
        await db.Set<MarketplaceListing>().Where(l => l.ShopId == shopId && itemIds.Contains(l.ItemId)).ToListAsync(ct);

    public Task ForgetListingsAsync(Guid shopId, DateTimeOffset listBeganAt, CancellationToken ct) =>
        db.Set<MarketplaceListing>().Where(l => l.ShopId == shopId && l.SeenAt < listBeganAt).ExecuteUpdateAsync(update => update.SetProperty(l => l.IsGone, true), ct);

    public Task MarkTriedAsync(Guid shopId, IReadOnlyCollection<string> numbers, DateTimeOffset now, CancellationToken ct) => numbers.Count == 0 ? Task.CompletedTask
        : db.Set<MarketplaceOrder>().Where(o => o.ShopId == shopId && numbers.Contains(o.Number)).ExecuteUpdateAsync(update => update.SetProperty(o => o.TriedAt, now), ct);

    public Task<MarketplaceListing?> FindListingAsync(Guid id, CancellationToken ct) => db.Set<MarketplaceListing>().SingleOrDefaultAsync(l => l.Id == id, ct);

    public Task<MarketplaceOrder?> FindOrderAsync(Guid shopId, string number, CancellationToken ct) => db.Set<MarketplaceOrder>().SingleOrDefaultAsync(o => o.ShopId == shopId && o.Number == number, ct);

    public void Add(MarketplaceShop shop) => db.Add(shop);

    public void Add(MarketplaceListing listing) => db.Add(listing);

    public void Add(MarketplaceOrder order) => db.Add(order);
}

internal sealed class MarketplaceConfigurations : IEntityTypeConfiguration<MarketplaceShop>, IEntityTypeConfiguration<MarketplaceListing>, IEntityTypeConfiguration<MarketplaceOrder>
{
    public void Configure(EntityTypeBuilder<MarketplaceShop> builder)
    {
        builder.ToTable("marketplace_shops");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Provider).HasMaxLength(20);
        builder.Property(s => s.Environment).HasMaxLength(20);
        builder.Property(s => s.Name).HasMaxLength(100);
        builder.Property(s => s.AppId).HasMaxLength(50);
        builder.Property(s => s.ServiceId).HasMaxLength(50);
        builder.Property(s => s.ShopNumber).HasMaxLength(50);
        builder.Property(s => s.ListPage).HasMaxLength(500);
        builder.Property(s => s.Problem).HasMaxLength(300);
        builder.HasIndex(s => s.Provider).IsUnique().HasFilter("removed_at IS NULL");
    }

    public void Configure(EntityTypeBuilder<MarketplaceListing> builder)
    {
        builder.ToTable("marketplace_listings");
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.ItemId).HasMaxLength(50);
        builder.Property(l => l.ModelId).HasMaxLength(50);
        builder.Property(l => l.Title).HasMaxLength(300);
        builder.Property(l => l.Sku).HasMaxLength(200);
        builder.Property(l => l.Problem).HasMaxLength(300);
        builder.HasIndex(l => new { l.ShopId, l.ItemId, l.ModelId }).IsUnique();
        builder.HasIndex(l => l.VariantId);
        builder.HasOne<MarketplaceShop>().WithMany().HasForeignKey(l => l.ShopId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<MarketplaceOrder> builder)
    {
        builder.ToTable("marketplace_orders");
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Number).HasMaxLength(50);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.Problem).HasMaxLength(300);
        builder.HasIndex(o => new { o.ShopId, o.Number }).IsUnique();
        builder.HasIndex(o => o.ShopId).HasFilter("problem IS NOT NULL").HasDatabaseName("ix_marketplace_orders_to_help");
        builder.HasOne<MarketplaceShop>().WithMany().HasForeignKey(o => o.ShopId).OnDelete(DeleteBehavior.Restrict);
    }
}
