using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Payments;

internal enum PaymentMethod
{
    Cash,
}

/// <summary>Money received for an order. Rows are only ever added.</summary>
internal sealed class Payment
{
    public Guid Id { get; init; }
    public Guid OrderId { get; init; }
    public PaymentMethod Method { get; init; }
    public decimal Amount { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Method).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(p => p.OrderId);
    }
}
