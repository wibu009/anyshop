using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Reviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Reviews;

internal sealed class ReviewRepository(AnyShopDbContext db) : IReviewRepository
{
    public async Task<ProductReview?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<ProductReview>([id], ct);
        return await db.Set<ProductReview>().SingleOrDefaultAsync(r => r.Id == id, ct);
    }

    public async Task<ProductReview?> LockAsync(Guid orderId, Guid productId, CancellationToken ct) =>
        await db.Set<ProductReview>().Where(r => r.OrderId == orderId && r.ProductId == productId).Select(r => (Guid?)r.Id).SingleOrDefaultAsync(ct) is { } id ? await LockAsync(id, ct) : null;

    public async Task<IReadOnlyList<ProductReview>> LockOfOrderAsync(Guid orderId, CancellationToken ct)
    {
        await db.LockRowsAsync<ProductReview>(await db.Set<ProductReview>().Where(r => r.OrderId == orderId).Select(r => r.Id).ToListAsync(ct), ct);
        return await db.Set<ProductReview>().Where(r => r.OrderId == orderId).ToListAsync(ct);
    }

    public void Add(ProductReview review) => db.Add(review);
}

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<ProductReview>
{
    public void Configure(EntityTypeBuilder<ProductReview> builder)
    {
        builder.ToTable("product_reviews", t => t.HasCheckConstraint("ck_product_reviews_rating", "rating BETWEEN 1 AND 5"));
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Text).HasMaxLength(2000);
        builder.Property(r => r.Name).HasMaxLength(60);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasActor(r => r.DecidedBy!, "decided_by");
        builder.HasIndex(r => new { r.OrderId, r.ProductId }).IsUnique();
        // What a page of a product shows.
        builder.HasIndex(r => new { r.ProductId, r.CreatedAt }).HasFilter("status = 'Approved'");
        builder.HasOne<Order>().WithMany().HasForeignKey(r => r.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
