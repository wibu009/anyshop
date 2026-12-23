using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Catalog;

internal enum TrackingMode
{
    Quantity,
}

public enum AttributeKind
{
    Text,
    Number,
    YesNo,
    Choice,
}

/// <param name="Key">Stays the same if the name changes, so stored values keep their meaning.</param>
public sealed record AttributeDefinition(
    string Key, string Name, AttributeKind Kind, bool Required, IReadOnlyList<string> Choices);

internal sealed class ProductType
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public TrackingMode TrackingMode { get; init; }
    public required List<AttributeDefinition> Attributes { get; init; }
}

internal sealed class Product
{
    public Guid Id { get; init; }
    public Guid ProductTypeId { get; init; }
    public required string Name { get; init; }
    public required JsonObject Attributes { get; init; }
    public List<Variant> Variants { get; } = [];
}

internal sealed class Variant
{
    public Guid Id { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public required string Sku { get; init; }
    public decimal Price { get; set; }

    /// <summary>Moving average cost of one piece across the shop (rule 4.2). Inventory keeps it up to date.</summary>
    public decimal AverageCost { get; init; }
}

internal static class CatalogConstraints
{
    public const string UniqueTypeName = "ix_product_types_name";
    public const string UniqueSku = "ix_variants_sku";
}

internal sealed class ProductTypeConfiguration : IEntityTypeConfiguration<ProductType>
{
    public void Configure(EntityTypeBuilder<ProductType> builder)
    {
        builder.ToTable("product_types");
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(100);
        builder.HasIndex(t => t.Name).IsUnique().HasDatabaseName(CatalogConstraints.UniqueTypeName);
        builder.Property(t => t.TrackingMode).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Attributes).HasColumnType("jsonb").HasConversion(
            v => JsonSerializer.Serialize(v, JsonSerializerOptions.Web),
            v => JsonSerializer.Deserialize<List<AttributeDefinition>>(v, JsonSerializerOptions.Web)!,
            new ValueComparer<List<AttributeDefinition>>((a, b) => ReferenceEquals(a, b), v => v.Count, v => v));
    }
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(200);
        builder.HasOne<ProductType>().WithMany().HasForeignKey(p => p.ProductTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(p => p.Attributes).HasColumnType("jsonb").HasConversion(
            v => v.ToJsonString(JsonSerializerOptions.Web),
            v => JsonNode.Parse(v, null, default)!.AsObject(),
            new ValueComparer<JsonObject>((a, b) => ReferenceEquals(a, b), v => v.Count, v => v));
    }
}

internal sealed class VariantConfiguration : IEntityTypeConfiguration<Variant>
{
    public void Configure(EntityTypeBuilder<Variant> builder)
    {
        builder.ToTable("variants");
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Sku).HasMaxLength(64);
        builder.Property(v => v.AverageCost).HasUnitCostPrecision();
        builder.HasIndex(v => v.Sku).IsUnique().HasDatabaseName(CatalogConstraints.UniqueSku);
        builder.HasOne(v => v.Product).WithMany(p => p.Variants).OnDelete(DeleteBehavior.Restrict);
    }
}
