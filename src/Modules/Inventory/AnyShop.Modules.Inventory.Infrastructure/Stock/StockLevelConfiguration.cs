using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Inventory.Infrastructure.Stock;

internal sealed class StockLevelConfiguration : IEntityTypeConfiguration<StockLevel>
{
    public void Configure(EntityTypeBuilder<StockLevel> builder)
    {
        builder.ToTable("stock_levels");
        builder.Ignore(l => l.Available);
        builder.HasKey(l => new { l.VariantId, l.LocationId });
        builder.HasOne<Location>().WithMany().HasForeignKey(l => l.LocationId).OnDelete(DeleteBehavior.Restrict);

        // The variant lock already makes changes take turns. If code ever forgets that lock, PostgreSQL's row
        // version makes the save fail instead of losing an update.
        builder.Property<uint>("xmin").IsRowVersion();
    }
}
