using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Customers;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>, IEntityTypeConfiguration<CustomerPayment>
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
        builder.HasActor(c => c.Actor);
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
}
