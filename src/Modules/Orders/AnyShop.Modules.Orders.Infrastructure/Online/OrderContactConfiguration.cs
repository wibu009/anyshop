using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Online;

internal sealed class OrderContactConfiguration : IEntityTypeConfiguration<OrderContact>
{
    public void Configure(EntityTypeBuilder<OrderContact> builder)
    {
        builder.ToTable("order_contacts");
        builder.HasKey(c => c.OrderId);
        builder.Property(c => c.OrderId).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(100);
        builder.Property(c => c.Phone).HasMaxLength(20);
        builder.Property(c => c.PhoneKey).HasMaxLength(9);
        builder.Property(c => c.Email).HasMaxLength(254);
        builder.Property(c => c.Address).HasMaxLength(500);
        builder.Property(c => c.Ward).HasMaxLength(100);
        builder.Property(c => c.Province).HasMaxLength(100);
        builder.Ignore(c => c.Street);
        builder.Property(c => c.Note).HasMaxLength(500);
        builder.HasIndex(c => c.PhoneKey);
        builder.HasOne<Order>().WithOne().HasForeignKey<OrderContact>(c => c.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
