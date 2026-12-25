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
        builder.Property(c => c.Provider).HasMaxLength(20);
        builder.Property(c => c.Environment).HasMaxLength(20);
        builder.Property(c => c.Code).HasMaxLength(50);
        builder.Property(c => c.PickUpId).HasMaxLength(50);
        builder.Property(c => c.PickUpText).HasMaxLength(300);
        builder.Property(c => c.Problem).HasMaxLength(300);
        builder.HasIndex(c => c.Name).IsUnique().HasFilter("removed_at IS NULL");
    }
}

internal sealed class CarrierBookingConfiguration : IEntityTypeConfiguration<CarrierBooking>
{
    public void Configure(EntityTypeBuilder<CarrierBooking> builder)
    {
        builder.ToTable("carrier_bookings");
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.Reference).HasMaxLength(50);
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.Stage).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.TrackingCode).HasMaxLength(100);
        builder.Property(b => b.Note).HasMaxLength(200);
        builder.Property(b => b.Problem).HasMaxLength(CarrierBooking.MostLetters);
        builder.Ignore(b => b.IsOpen);
        builder.HasActor(b => b.Actor);
        builder.HasIndex(b => b.Reference).IsUnique();
        // Two carriers never come for the same goods.
        builder.HasIndex(b => b.OrderId).IsUnique().HasFilter("status IN ('Waiting', 'Booked', 'Cancelling')").HasDatabaseName("ix_carrier_bookings_open");
        builder.HasIndex(b => new { b.CarrierId, b.TrackingCode });
        builder.HasIndex(b => b.OrderId).HasFilter("needs_look").HasDatabaseName("ix_carrier_bookings_needs_look");
        builder.HasOne<Order>().WithMany().HasForeignKey(b => b.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CarrierLink>().WithMany().HasForeignKey(b => b.CarrierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Shipment>().WithMany().HasForeignKey(b => b.ShipmentId).OnDelete(DeleteBehavior.Restrict);
    }
}
