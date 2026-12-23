using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Application;
using AnyShop.Modules.Inventory.Domain.Counts;
using AnyShop.Modules.Inventory.Domain.Locations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Inventory.Infrastructure.Counts;

internal sealed class StockCountConfiguration : IEntityTypeConfiguration<StockCount>
{
    public void Configure(EntityTypeBuilder<StockCount> builder)
    {
        builder.ToTable("stock_counts");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasActor(c => c.Actor);
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Location>().WithMany().HasForeignKey(c => c.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.Lines).WithOne().HasForeignKey(l => l.StockCountId).OnDelete(DeleteBehavior.Restrict);

        // Two open counts of the same goods would correct the same difference twice.
        builder.HasIndex(c => c.LocationId).IsUnique().HasFilter("status = 'Open'").HasDatabaseName(UniqueConstraints.OpenCount);
    }
}
