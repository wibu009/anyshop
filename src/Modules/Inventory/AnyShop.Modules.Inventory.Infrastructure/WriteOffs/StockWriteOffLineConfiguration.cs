using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.WriteOffs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Inventory.Infrastructure.WriteOffs;

internal sealed class StockWriteOffLineConfiguration : IEntityTypeConfiguration<StockWriteOffLine>
{
    public void Configure(EntityTypeBuilder<StockWriteOffLine> builder)
    {
        builder.ToTable("stock_write_off_lines");
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.UnitCost).HasUnitCostPrecision();
        builder.HasOne<StockUnit>().WithMany().HasForeignKey(l => l.UnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
