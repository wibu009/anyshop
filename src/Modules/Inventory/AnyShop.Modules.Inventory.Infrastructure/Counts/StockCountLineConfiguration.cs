using AnyShop.Modules.Inventory.Domain.Counts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Inventory.Infrastructure.Counts;

internal sealed class StockCountLineConfiguration : IEntityTypeConfiguration<StockCountLine>
{
    public void Configure(EntityTypeBuilder<StockCountLine> builder)
    {
        builder.ToTable("stock_count_lines");
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.HasIndex(l => new { l.StockCountId, l.VariantId }).IsUnique();
    }
}
