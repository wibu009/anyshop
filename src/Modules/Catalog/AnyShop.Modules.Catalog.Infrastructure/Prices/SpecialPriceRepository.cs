using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Catalog.Domain.Prices;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Catalog.Infrastructure.Prices;

internal sealed class SpecialPriceRepository(AnyShopDbContext db) : ISpecialPriceRepository
{
    public async Task<IReadOnlyList<SpecialPrice>> GetAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        await db.Set<SpecialPrice>().Where(p => variantIds.Contains(p.VariantId)).ToListAsync(ct);

    public void Replace(IEnumerable<SpecialPrice> old, IEnumerable<SpecialPrice> prices)
    {
        db.RemoveRange(old);
        db.AddRange(prices);
    }
}

internal sealed class SpecialPriceConfiguration : IEntityTypeConfiguration<SpecialPrice>
{
    public void Configure(EntityTypeBuilder<SpecialPrice> builder)
    {
        builder.ToTable("special_prices", t => t.HasCheckConstraint("ck_special_prices_kind", "(location_id IS NOT NULL AND group_id IS NULL AND from_quantity = 0) OR (location_id IS NULL AND (group_id IS NOT NULL OR from_quantity > 0))"));
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.HasIndex(p => new { p.VariantId, p.LocationId, p.GroupId, p.FromQuantity }).IsUnique().AreNullsDistinct(false);
        builder.HasOne<Variant>().WithMany().HasForeignKey(p => p.VariantId).OnDelete(DeleteBehavior.Restrict);
    }
}
