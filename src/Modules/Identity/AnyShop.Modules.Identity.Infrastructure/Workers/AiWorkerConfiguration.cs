using AnyShop.Modules.Identity.Domain.Users;
using AnyShop.Modules.Identity.Domain.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Identity.Infrastructure.Workers;

internal sealed class AiWorkerConfiguration : IEntityTypeConfiguration<AiWorker>
{
    public void Configure(EntityTypeBuilder<AiWorker> builder)
    {
        builder.ToTable("ai_workers");
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.Property(w => w.Name).HasMaxLength(100);
        builder.Property(w => w.Job).HasConversion<string>().HasMaxLength(30);
        builder.Property(w => w.KeyHash).HasMaxLength(64);
        builder.Property(w => w.LockReason).HasMaxLength(200);
        builder.HasIndex(w => w.KeyHash).IsUnique();
        builder.ComplexProperty(w => w.Limits);
        builder.HasOne<User>().WithMany().HasForeignKey(w => w.ResponsibleUserId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_ai_workers_users_responsible_user_id");
    }
}
