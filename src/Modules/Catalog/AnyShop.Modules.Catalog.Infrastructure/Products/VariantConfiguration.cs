using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Catalog.Application;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Catalog.Infrastructure.Products;

internal sealed class VariantConfiguration : IEntityTypeConfiguration<Variant>
{
    public void Configure(EntityTypeBuilder<Variant> builder)
    {
        builder.ToTable("variants");
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Sku).HasMaxLength(64);
        builder.Property(v => v.Barcode).HasMaxLength(64);
        builder.Property(v => v.OptionValues).HasJsonColumn();
        builder.Property(v => v.AverageCost).HasUnitCostPrecision();
        builder.HasIndex(v => v.Sku).IsUnique().HasDatabaseName(UniqueConstraints.Sku);
        builder.HasIndex(v => v.Barcode).IsUnique().HasFilter("NOT is_archived").HasDatabaseName(UniqueConstraints.Barcode);
        builder.HasOne(v => v.Product).WithMany(p => p.Variants).OnDelete(DeleteBehavior.Restrict);

        // One variant for each combination of option values.
        builder.HasIndex(v => new { v.ProductId, v.OptionValues }).IsUnique();
    }
}
