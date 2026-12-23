using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Inventory.Infrastructure.Stock;

internal sealed class StockUnitConfiguration : IEntityTypeConfiguration<StockUnit>
{
    public void Configure(EntityTypeBuilder<StockUnit> builder)
    {
        builder.ToTable("stock_units");
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Serial).HasMaxLength(64);
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(u => u.Note).HasMaxLength(500);
        builder.HasIndex(u => new { u.VariantId, u.Serial }).IsUnique();
        builder.HasIndex(u => u.Serial);
        builder.HasOne<Location>().WithMany().HasForeignKey(u => u.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GoodsReceipt>().WithMany().HasForeignKey(u => u.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);

        // As with stock levels: if code ever forgets the variant lock, the save fails instead of selling a piece twice.
        builder.Property<uint>("xmin").IsRowVersion();
    }
}
