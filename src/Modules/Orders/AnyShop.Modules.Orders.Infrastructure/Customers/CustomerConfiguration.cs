using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Customers;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>, IEntityTypeConfiguration<CustomerPayment>, IEntityTypeConfiguration<PointMove>, IEntityTypeConfiguration<CustomerGroup>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(100);
        builder.Property(c => c.Phone).HasMaxLength(20);
        builder.Property(c => c.PhoneKey).HasMaxLength(9);
        builder.HasIndex(c => c.PhoneKey).IsUnique().HasFilter("removed_at IS NULL");
        builder.Property(c => c.Note).HasMaxLength(500);
        builder.HasOne<CustomerGroup>().WithMany().HasForeignKey(c => c.GroupId).OnDelete(DeleteBehavior.SetNull);
        builder.HasActor(c => c.Actor);
    }

    public void Configure(EntityTypeBuilder<CustomerGroup> builder)
    {
        builder.ToTable("customer_groups");
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.Property(g => g.Name).HasMaxLength(60);
        builder.HasIndex(g => g.Name).IsUnique();
        builder.Property(g => g.Percent).HasPrecision(5, 2);
    }

    public void Configure(EntityTypeBuilder<CustomerPayment> builder)
    {
        builder.ToTable("customer_payments");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Fingerprint).HasMaxLength(64);
        builder.HasActor(p => p.Actor);
        builder.HasIndex(p => p.CustomerId);
        builder.HasOne<Customer>().WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<PointMove> builder)
    {
        builder.ToTable("point_moves");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Reason).HasMaxLength(200);
        builder.HasActor(m => m.Actor);
        builder.HasIndex(m => m.CustomerId);
        builder.HasOne<Customer>().WithMany().HasForeignKey(m => m.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Order>().WithMany().HasForeignKey(m => m.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Return>().WithMany().HasForeignKey(m => m.ReturnId).OnDelete(DeleteBehavior.Restrict);
    }
}
