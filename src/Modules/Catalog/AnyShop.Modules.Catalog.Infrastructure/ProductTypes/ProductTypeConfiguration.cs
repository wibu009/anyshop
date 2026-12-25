using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Catalog.Infrastructure.ProductTypes;

internal sealed class ProductTypeConfiguration : IEntityTypeConfiguration<ProductType>
{
    public void Configure(EntityTypeBuilder<ProductType> builder)
    {
        builder.ToTable("product_types");
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Key).HasMaxLength(50);
        builder.HasIndex(t => t.Key).IsUnique();
        builder.Property(t => t.Name).HasMaxLength(100);
        builder.Property(t => t.TrackingMode).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Unit).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.TaxRate).HasPrecision(5, 2);
        builder.Property(t => t.Attributes).HasJsonColumn();
        builder.Property(t => t.Options).HasJsonColumn();
        builder.Property(t => t.Extras).HasJsonColumn();
    }
}
