using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Orders;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Number).HasMaxLength(20);
        builder.HasIndex(o => o.Number).IsUnique();
        builder.HasIndex(o => o.CreatedAt);
        builder.HasIndex(o => o.HandedOverAt);
        builder.Property(o => o.Channel).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.PaymentStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.FulfillmentStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.DiscountReason).HasMaxLength(200);
        builder.HasActor(o => o.Actor);
        builder.Property(o => o.Fingerprint).HasMaxLength(64);
        builder.Property(o => o.Currency).HasMaxLength(3);
        builder.Property(o => o.Delivery).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.PaymentChoice).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.Source).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(o => o.SealedToken);
        builder.Property(o => o.TrackingHash).HasMaxLength(64);
        builder.HasIndex(o => o.TrackingHash).IsUnique();
        builder.Property(o => o.FoundTrackingHash).HasMaxLength(64);
        builder.HasIndex(o => o.FoundTrackingHash).IsUnique();
        builder.Property(o => o.AccountTrackingHash).HasMaxLength(64);
        builder.HasIndex(o => o.AccountTrackingHash).IsUnique();
        builder.HasIndex(o => o.AccountId).HasFilter("account_id IS NOT NULL");
        builder.HasIndex(o => o.CustomerId).HasFilter("customer_id IS NOT NULL");
        builder.HasOne<CarrierLink>().WithMany().HasForeignKey(o => o.CarrierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Customer>().WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tab>().WithMany().HasForeignKey(o => o.TabId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(o => o.TabId).HasFilter("tab_id IS NOT NULL");
        builder.HasIndex(o => o.LocationId).HasDatabaseName("ix_orders_open_online").HasFilter("channel = 'Online' AND status = 'Confirmed' AND fulfillment_status = 'Unfulfilled'");
        builder.HasIndex(o => o.Owed).HasFilter("owed > 0");
        builder.HasIndex(o => o.ConfirmBefore).HasFilter("confirm_before IS NOT NULL");
        builder.HasIndex(o => o.PayBefore).HasFilter("pay_before IS NOT NULL");
        builder.Property(o => o.LineNotes).HasJsonColumn();
        builder.Property(o => o.CancelReason).HasMaxLength(300);
        builder.HasOne<Return>().WithOne().HasForeignKey<Order>(o => o.ExchangeReturnId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(o => o.Rules).WithOne().HasForeignKey(r => r.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
