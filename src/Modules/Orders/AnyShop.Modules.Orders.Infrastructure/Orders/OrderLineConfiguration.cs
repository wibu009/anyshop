using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Orders;

internal sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.ToTable("order_lines");
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.ProductName).HasMaxLength(200);
        builder.HasIndex(l => l.WarrantyMonths).HasFilter("warranty_months > 0");
        builder.HasIndex(l => l.Serial).HasFilter("serial IS NOT NULL");
        builder.Property(l => l.Extras).HasJsonColumn();
        builder.Property(l => l.Ingredients).HasJsonColumn();
        builder.Ignore(l => l.NewNote);
        builder.Property(l => l.Sku).HasMaxLength(64);
        builder.Property(l => l.Serial).HasMaxLength(64);
        builder.Property(l => l.Unit).HasConversion<string>().HasMaxLength(20);
        builder.Property(l => l.TaxRate).HasPrecision(5, 2);
        builder.Property(l => l.UnitCost).HasUnitCostPrecision();
    }
}
