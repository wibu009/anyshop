using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Payments.Infrastructure;

internal sealed class RefundRequestConfiguration : IEntityTypeConfiguration<RefundRequest>
{
    public void Configure(EntityTypeBuilder<RefundRequest> builder)
    {
        builder.ToTable("refund_requests");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Destination).HasMaxLength(300);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(r => r.OrderId);
        builder.HasActor(r => r.RequestedBy, "requested_by");
        builder.HasActor(r => r.DecidedBy!, "decided_by");
    }
}
