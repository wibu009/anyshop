using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(5000);
        builder.Property(p => p.Slug).HasMaxLength(100);
        builder.HasIndex(p => p.Slug).IsUnique();
        builder.Property(p => p.Sku).HasMaxLength(64);
        builder.HasOne<Category>().WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(p => p.Type).WithMany().HasForeignKey(p => p.ProductTypeId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_products_product_type_product_type_id");
        builder.Property(p => p.Attributes).HasColumnType("jsonb").HasConversion(
            v => v.ToJsonString(JsonSerializerOptions.Web),
            v => JsonNode.Parse(v, null, default)!.AsObject(),
            new ValueComparer<JsonObject>((a, b) => ReferenceEquals(a, b), v => v.Count, v => v));
    }
}
