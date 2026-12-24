using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Suppliers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Inventory.Infrastructure.GoodsReceipts;

internal sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        builder.ToTable("goods_receipts");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasActor(r => r.Actor);
        builder.Property(r => r.Fingerprint).HasMaxLength(64);
        builder.Property(r => r.SupplierReference).HasMaxLength(100);
        builder.Property(r => r.PaidFrom).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(r => r.CreatedAt);
        builder.HasOne<Supplier>().WithMany().HasForeignKey(r => r.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Location>().WithMany().HasForeignKey(r => r.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Lines).WithOne().HasForeignKey(l => l.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);
    }
}
