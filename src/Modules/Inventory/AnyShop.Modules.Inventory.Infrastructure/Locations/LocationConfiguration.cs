using AnyShop.Modules.Inventory.Domain.Locations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Inventory.Infrastructure.Locations;

internal sealed class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> builder)
    {
        builder.ToTable("locations");
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Name).HasMaxLength(100);
        builder.Property(l => l.Address).HasMaxLength(300);
        builder.Property(l => l.SeededAs).HasMaxLength(100);
        builder.HasIndex(l => l.Name).IsUnique();
        builder.HasIndex(l => l.SellsOnline).IsUnique().HasFilter("sells_online");
    }
}
