using AnyShop.Modules.Identity.Domain.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Identity.Infrastructure.Security;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Recipient).HasMaxLength(254);
        builder.Property(n => n.Subject).HasMaxLength(200);
        builder.Property(n => n.Body).HasMaxLength(4000);
        builder.Property(n => n.CancelTokenHash).HasMaxLength(64);
        builder.HasIndex(n => n.CancelTokenHash);
        builder.HasIndex(n => n.NextAttemptAt);
        builder.HasOne<PendingChange>().WithMany().HasForeignKey(n => n.PendingChangeId).OnDelete(DeleteBehavior.Restrict);
    }
}
