using AnyShop.Modules.Identity.Domain.Assistants;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Identity.Infrastructure.Assistants;

internal sealed class AiAssistantConfiguration : IEntityTypeConfiguration<AiAssistant>
{
    public void Configure(EntityTypeBuilder<AiAssistant> builder)
    {
        builder.ToTable("ai_assistants");
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Name).HasMaxLength(100);
        builder.Property(a => a.KeyHash).HasMaxLength(64);
        builder.HasIndex(a => a.KeyHash).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.ResponsibleUserId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_ai_assistants_users_responsible_user_id");
    }
}
