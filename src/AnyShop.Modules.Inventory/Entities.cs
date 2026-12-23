using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Inventory;

internal sealed class Location
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
}

internal sealed class GoodsReceipt
{
    public Guid Id { get; init; }
    public Guid LocationId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<GoodsReceiptLine> Lines { get; } = [];
}

internal sealed class GoodsReceiptLine
{
    public Guid Id { get; init; }
    public Guid GoodsReceiptId { get; init; }
    public Guid VariantId { get; init; }
    public decimal Quantity { get; init; }
    public decimal UnitCost { get; init; }
}

internal enum MovementReason
{
    Receipt,
    Sale,
}

/// <summary>One entry of the stock ledger. Rows are only ever added.</summary>
internal sealed class StockMovement
{
    public long Id { get; init; }
    public Guid VariantId { get; init; }
    public Guid LocationId { get; init; }
    public decimal Quantity { get; init; }
    public MovementReason Reason { get; init; }

    /// <summary>The receipt, order or return that caused the movement, depending on the reason.</summary>
    public Guid SourceId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>The sum of the ledger per variant and location, kept for speed. It can always be rebuilt.</summary>
internal sealed class StockLevel
{
    public Guid VariantId { get; init; }
    public Guid LocationId { get; init; }
    public decimal OnHand { get; init; }
}

internal sealed class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> builder)
    {
        builder.ToTable("locations");
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Name).HasMaxLength(100);
        builder.HasIndex(l => l.Name).IsUnique();
    }
}

internal sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        builder.ToTable("goods_receipts");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasOne<Location>().WithMany().HasForeignKey(r => r.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Lines).WithOne().HasForeignKey(l => l.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptLine> builder)
    {
        builder.ToTable("goods_receipt_lines");
        builder.Property(l => l.Id).ValueGeneratedNever();
    }
}

internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements");
        builder.Property(m => m.Reason).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Location>().WithMany().HasForeignKey(m => m.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.VariantId, m.Id });
    }
}

internal sealed class StockLevelConfiguration : IEntityTypeConfiguration<StockLevel>
{
    public void Configure(EntityTypeBuilder<StockLevel> builder)
    {
        builder.ToTable("stock_levels");
        builder.HasKey(l => new { l.VariantId, l.LocationId });
        builder.HasOne<Location>().WithMany().HasForeignKey(l => l.LocationId).OnDelete(DeleteBehavior.Restrict);
    }
}
