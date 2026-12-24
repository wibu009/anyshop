using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Common.Infrastructure.Outbox;

/// <summary>One piece of work, and how far it is.</summary>
internal sealed class OutboxMessage
{
    public Guid Id { get; init; }
    public required string Kind { get; init; }
    public Guid SubjectId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public int Attempts { get; init; }
    public DateTimeOffset NextAttemptAt { get; init; }
    public DateTimeOffset? DoneAt { get; init; }

    /// <summary>Only the kind of the error, because its text may contain details of a customer.</summary>
    public string? LastError { get; init; }
}

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Kind).HasMaxLength(50);
        builder.Property(m => m.LastError).HasMaxLength(200);
        builder.HasIndex(m => m.NextAttemptAt).HasFilter("done_at IS NULL");
    }
}
