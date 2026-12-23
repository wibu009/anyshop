using System.Text.Json;
using AnyShop.Modules.Catalog.Application;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Catalog.Infrastructure.ProductTypes;

internal sealed class ProductTypeConfiguration : IEntityTypeConfiguration<ProductType>
{
    public void Configure(EntityTypeBuilder<ProductType> builder)
    {
        builder.ToTable("product_types");
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(100);
        builder.HasIndex(t => t.Name).IsUnique().HasDatabaseName(UniqueConstraints.TypeName);
        builder.Property(t => t.TrackingMode).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Attributes).HasColumnType("jsonb").HasConversion(
            v => JsonSerializer.Serialize(v, JsonSerializerOptions.Web),
            v => JsonSerializer.Deserialize<List<AttributeDefinition>>(v, JsonSerializerOptions.Web)!,
            new ValueComparer<IReadOnlyList<AttributeDefinition>>((a, b) => ReferenceEquals(a, b), v => v.Count, v => v));
    }
}
