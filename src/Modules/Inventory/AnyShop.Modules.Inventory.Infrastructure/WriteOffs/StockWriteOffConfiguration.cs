using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.WriteOffs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Inventory.Infrastructure.WriteOffs;

internal sealed class StockWriteOffConfiguration : IEntityTypeConfiguration<StockWriteOff>
{
    public void Configure(EntityTypeBuilder<StockWriteOff> builder)
    {
        builder.ToTable("stock_write_offs");
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.HasActor(w => w.Actor);
        builder.Property(w => w.Reason).HasConversion<string>().HasMaxLength(20);
        builder.Property(w => w.Note).HasMaxLength(500);
        builder.Property(w => w.Fingerprint).HasMaxLength(64);
        builder.HasOne<Location>().WithMany().HasForeignKey(w => w.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(w => w.Lines).WithOne().HasForeignKey(l => l.StockWriteOffId).OnDelete(DeleteBehavior.Restrict);
    }
}
