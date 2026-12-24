using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain.Gateways;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Payments.Infrastructure.Gateways;

internal sealed class GatewayConfigurations
    : IEntityTypeConfiguration<GatewaySetup>, IEntityTypeConfiguration<GatewayPayment>, IEntityTypeConfiguration<GatewayRefund>
{
    public void Configure(EntityTypeBuilder<GatewaySetup> builder)
    {
        builder.ToTable("gateway_setups");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Gateway).HasMaxLength(30);
        builder.Property(s => s.Environment).HasMaxLength(20);
        builder.Property(s => s.Values).HasColumnType("jsonb");
        builder.HasIndex(s => s.Gateway).IsUnique().HasFilter("is_current");
        // Customers pay through one gateway.
        builder.HasIndex(s => s.IsEnabled).IsUnique().HasFilter("is_enabled");
    }

    public void Configure(EntityTypeBuilder<GatewayPayment> builder)
    {
        builder.ToTable("gateway_payments");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Number).HasMaxLength(100);
        builder.Property(p => p.Detail).HasMaxLength(300);
        builder.HasIndex(p => p.OrderId);
        builder.HasOne<GatewaySetup>().WithMany().HasForeignKey(p => p.SetupId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<GatewayRefund> builder)
    {
        builder.ToTable("gateway_refunds");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Detail).HasMaxLength(300);
        builder.Property(r => r.Number).HasMaxLength(100);
        builder.HasActor(r => r.RequestedBy, "requested_by");
        builder.HasIndex(r => r.OrderId);
        builder.HasIndex(r => r.PaymentId).IsUnique().HasFilter("status = 'Waiting'");
        builder.HasOne<GatewayPayment>().WithMany().HasForeignKey(r => r.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }
}
