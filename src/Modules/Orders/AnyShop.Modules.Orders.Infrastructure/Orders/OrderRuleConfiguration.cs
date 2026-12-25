using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Orders;

internal sealed class OrderRuleConfiguration : IEntityTypeConfiguration<OrderRule>
{
    public void Configure(EntityTypeBuilder<OrderRule> builder)
    {
        builder.ToTable("order_rules");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Key).HasMaxLength(100);
        builder.Property(r => r.Name).HasMaxLength(80);
        builder.Property(r => r.Action).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Text).HasMaxLength(200);
        builder.Property(r => r.Code).HasMaxLength(30);
        builder.HasIndex(r => r.Code).HasFilter("code IS NOT NULL");
    }
}
