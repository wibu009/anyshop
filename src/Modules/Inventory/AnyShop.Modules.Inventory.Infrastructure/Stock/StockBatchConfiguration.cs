using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Inventory.Infrastructure.Stock;

internal sealed class StockBatchConfiguration : IEntityTypeConfiguration<StockBatch>
{
    public void Configure(EntityTypeBuilder<StockBatch> builder)
    {
        builder.ToTable("stock_batches");
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.Code).HasMaxLength(50);
        builder.HasIndex(b => new { b.VariantId, b.LocationId, b.Code, b.ExpiresOn }).IsUnique();
        builder.HasIndex(b => b.ExpiresOn).HasFilter("on_hand <> 0");
        builder.HasOne<Location>().WithMany().HasForeignKey(b => b.LocationId).OnDelete(DeleteBehavior.Restrict);

        // As for the levels: a forgotten lock makes the save fail instead of losing an update.
        builder.Property<uint>("xmin").IsRowVersion();
    }
}
