using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Online;

internal sealed class DeliveryStepConfiguration : IEntityTypeConfiguration<DeliveryStep>
{
    public void Configure(EntityTypeBuilder<DeliveryStep> builder)
    {
        builder.ToTable("delivery_steps");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.Place).HasMaxLength(100);
        builder.Property(s => s.Note).HasMaxLength(200);
        builder.HasActor(s => s.Actor);
        builder.HasIndex(s => s.OrderId);
        builder.HasOne<Order>().WithMany().HasForeignKey(s => s.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CarrierLinkConfiguration : IEntityTypeConfiguration<CarrierLink>
{
    public void Configure(EntityTypeBuilder<CarrierLink> builder)
    {
        builder.ToTable("carrier_links");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(100);
        builder.Property(c => c.Secret).HasMaxLength(1000);
        builder.HasIndex(c => c.Name).IsUnique().HasFilter("removed_at IS NULL");
    }
}
