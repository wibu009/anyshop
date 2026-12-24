using AnyShop.Common.Application.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Common.Infrastructure.Data;

internal sealed class TemporaryNoteRow
{
    public Guid Id { get; init; }
    public required string Kind { get; init; }
    public required string Owner { get; init; }
    public string? Text { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}

internal sealed class TemporaryNoteConfiguration : IEntityTypeConfiguration<TemporaryNoteRow>
{
    public void Configure(EntityTypeBuilder<TemporaryNoteRow> builder)
    {
        builder.ToTable("temporary_notes");
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Kind).HasMaxLength(50);
        builder.Property(n => n.Owner).HasMaxLength(100);
        builder.HasIndex(n => new { n.Kind, n.Owner, n.ExpiresAt });
        builder.HasIndex(n => n.ExpiresAt);
    }
}

internal sealed class TemporaryNotes(SideConnections connections, TimeProvider clock) : ITemporaryNotes
{
    /// <summary>Every new note clears away a few old ones, so the table stays small without a worker.</summary>
    private const int ClearedAtOnce = 100;

    public async Task<Guid> AddAsync(string kind, string owner, string? text, TimeSpan lifetime, int most, CancellationToken ct)
    {
        await using var db = connections.Open();
        var note = await SaveAsync(db, kind, owner, text, lifetime, ct);
        // Counting thousands of notes for every new one would make a flood worse, so a large limit is only checked now and then.
        if (Random.Shared.Next(Math.Max(1, most / 100)) == 0)
        {
            await db.Database.ExecuteSqlAsync(
                $"DELETE FROM temporary_notes WHERE id IN (SELECT id FROM temporary_notes WHERE kind = {kind} AND owner = {owner} ORDER BY expires_at DESC OFFSET {most})", ct);
        }

        return note;
    }

    public async Task<TemporaryNote?> TakeAsync(Guid id, string kind, string owner, CancellationToken ct)
    {
        await using var db = connections.Open();
        // Of two requests at the same moment, only one gets the row back.
        var taken = await db.Set<TemporaryNoteRow>().FromSql($"DELETE FROM temporary_notes WHERE id = {id} RETURNING *").AsNoTracking().ToListAsync(ct);
        return taken is [var note] && note.Kind == kind && note.Owner == owner && clock.GetUtcNow() < note.ExpiresAt ? new TemporaryNote(note.Text) : null;
    }

    public async Task<TemporaryNote?> FindLatestAsync(string kind, string owner, CancellationToken ct)
    {
        await using var db = connections.Open();
        var now = clock.GetUtcNow();
        return await db.Set<TemporaryNoteRow>().AsNoTracking().Where(n => n.Kind == kind && n.Owner == owner && n.ExpiresAt > now)
            .OrderByDescending(n => n.ExpiresAt).FirstOrDefaultAsync(ct) is { } note ? new TemporaryNote(note.Text) : null;
    }

    public async Task ClearAsync(string kind, string owner, CancellationToken ct)
    {
        await using var db = connections.Open();
        await db.Set<TemporaryNoteRow>().Where(n => n.Kind == kind && n.Owner == owner).ExecuteDeleteAsync(ct);
    }

    public async Task ClearExpiredAsync(CancellationToken ct)
    {
        await using var db = connections.Open();
        var now = clock.GetUtcNow();
        await db.Set<TemporaryNoteRow>().Where(n => n.ExpiresAt <= now).ExecuteDeleteAsync(ct);
    }

    public async Task<bool> MayTryAsync(string kind, string owner, int most, TimeSpan window, CancellationToken ct)
    {
        await using var db = connections.Open();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Otherwise many tries at the same moment would all see the same number.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"{kind}:{owner}"}, 0))", ct);
        var now = clock.GetUtcNow();
        if (await db.Set<TemporaryNoteRow>().CountAsync(n => n.Kind == kind && n.Owner == owner && n.ExpiresAt > now, ct) >= most)
        {
            return false;
        }

        await SaveAsync(db, kind, owner, text: null, window, ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private async Task<Guid> SaveAsync(AnyShopDbContext db, string kind, string owner, string? text, TimeSpan lifetime, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.Database.ExecuteSqlAsync(
            $"DELETE FROM temporary_notes WHERE id IN (SELECT id FROM temporary_notes WHERE expires_at <= {now} LIMIT {ClearedAtOnce} FOR UPDATE SKIP LOCKED)", ct);
        var note = new TemporaryNoteRow { Id = Guid.NewGuid(), Kind = kind, Owner = owner, Text = text, ExpiresAt = now + lifetime };
        db.Add(note);
        await db.SaveChangesAsync(ct);
        return note.Id;
    }
}
