using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Online;

internal sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("shipments");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Carrier).HasMaxLength(100);
        builder.Property(s => s.TrackingCode).HasMaxLength(100);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.FailureReason).HasMaxLength(200);
        builder.HasActor(s => s.Actor);
        builder.HasIndex(s => s.OrderId);
        builder.HasIndex(s => s.CourierId);
        builder.HasIndex(s => s.TrackingCode);
        builder.HasOne<Order>().WithMany().HasForeignKey(s => s.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
