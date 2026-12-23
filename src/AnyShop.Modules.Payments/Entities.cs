using AnyShop.Shared;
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
    public required Actor Actor { get; init; }
}

/// <summary>Money given back. Rows are only ever added.</summary>
internal sealed class Refund
{
    public Guid Id { get; init; }
    public Guid OrderId { get; init; }

    /// <summary>Empty when money is refunded without goods coming back (rule 7.3).</summary>
    public Guid? ReturnId { get; init; }
    public PaymentMethod Method { get; init; }
    public decimal Amount { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public required Actor Actor { get; init; }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Method).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(p => p.OrderId);
        builder.HasActor(p => p.Actor);
    }
}

internal sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("refunds");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Method).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(r => r.OrderId);
        builder.HasActor(r => r.Actor);
    }
}
