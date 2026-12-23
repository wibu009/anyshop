using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders;

internal enum OrderChannel
{
    Counter,
}

internal enum OrderStatus
{
    Draft,
    Confirmed,
    Completed,
    Cancelled,
}

internal enum PaymentStatus
{
    Unpaid,
    PartiallyPaid,
    Paid,
    PartiallyRefunded,
    Refunded,
}

internal enum FulfillmentStatus
{
    Unfulfilled,
    PartiallyFulfilled,
    Fulfilled,
}

internal static class PaymentStatuses
{
    /// <summary>The status follows from the money received and given back (rule 5.1).</summary>
    public static PaymentStatus Calculate(decimal total, decimal paid, decimal refunded) =>
        refunded > 0 ? (refunded >= paid ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded)
        : paid >= total ? PaymentStatus.Paid
        : paid > 0 ? PaymentStatus.PartiallyPaid
        : PaymentStatus.Unpaid;
}

internal sealed class Order
{
    public Guid Id { get; init; }
    public required string Number { get; init; }
    public OrderChannel Channel { get; init; }
    public Guid LocationId { get; init; }
    public OrderStatus Status { get; init; }
    public PaymentStatus PaymentStatus { get; set; }
    public FulfillmentStatus FulfillmentStatus { get; init; }
    public required string Currency { get; init; }
    public decimal Total { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public required Actor Actor { get; init; }
    public required string Fingerprint { get; init; }
    public List<OrderLine> Lines { get; } = [];
}

/// <summary>Copies everything it needs from the product at the time of sale (rule 5.6). Never edited.</summary>
internal sealed class OrderLine
{
    public Guid Id { get; init; }
    public Guid OrderId { get; init; }
    public int Position { get; init; }
    public Guid VariantId { get; init; }
    public required string ProductName { get; init; }
    public required string Sku { get; init; }
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal LineTotal { get; init; }

    /// <summary>The average cost of one piece when it was sold (rule 4.3).</summary>
    public decimal UnitCost { get; init; }
}

internal enum ReturnCondition
{
    Resellable,
}

/// <summary>Goods that came back from an order. Never edited.</summary>
internal sealed class Return
{
    public Guid Id { get; init; }
    public Guid OrderId { get; init; }
    public Guid LocationId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public required Actor Actor { get; init; }
    public required string Fingerprint { get; init; }
    public List<ReturnLine> Lines { get; } = [];
}

internal sealed class ReturnLine
{
    public Guid Id { get; init; }
    public Guid ReturnId { get; init; }
    public Guid OrderLineId { get; init; }
    public decimal Quantity { get; init; }
    public ReturnCondition Condition { get; init; }
}

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Number).HasMaxLength(20);
        builder.HasIndex(o => o.Number).IsUnique();
        builder.HasIndex(o => o.CreatedAt);
        builder.Property(o => o.Channel).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.PaymentStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.FulfillmentStatus).HasConversion<string>().HasMaxLength(20);
        builder.HasActor(o => o.Actor);
        builder.Property(o => o.Fingerprint).HasMaxLength(64);
        builder.Property(o => o.Currency).HasMaxLength(3);
        builder.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.ToTable("order_lines");
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.ProductName).HasMaxLength(200);
        builder.Property(l => l.Sku).HasMaxLength(64);
        builder.Property(l => l.UnitCost).HasUnitCostPrecision();
    }
}

internal sealed class ReturnConfiguration : IEntityTypeConfiguration<Return>
{
    public void Configure(EntityTypeBuilder<Return> builder)
    {
        builder.ToTable("returns");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasActor(r => r.Actor);
        builder.Property(r => r.Fingerprint).HasMaxLength(64);
        builder.HasOne<Order>().WithMany().HasForeignKey(r => r.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Lines).WithOne().HasForeignKey(l => l.ReturnId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReturnLineConfiguration : IEntityTypeConfiguration<ReturnLine>
{
    public void Configure(EntityTypeBuilder<ReturnLine> builder)
    {
        builder.ToTable("return_lines");
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Condition).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<OrderLine>().WithMany().HasForeignKey(l => l.OrderLineId).OnDelete(DeleteBehavior.Restrict);
    }
}
