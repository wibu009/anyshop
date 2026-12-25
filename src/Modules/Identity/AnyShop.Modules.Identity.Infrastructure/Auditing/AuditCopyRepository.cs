using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Identity.Infrastructure.Auditing;

internal sealed class AuditCopyRepository(AnyShopDbContext db) : IAuditCopyRepository
{
    public async Task<AuditCopy> GetAsync(CancellationToken ct) =>
        await db.Set<AuditCopy>().SingleOrDefaultAsync(ct) ?? db.Add(AuditCopy.Begin()).Entity;

    public async Task<(long EntryId, long Transaction)> LookAsync(CancellationToken ct)
    {
        // Only PostgreSQL knows its transactions. Both numbers come from the same moment, because it is one statement.
        var seen = await db.Database.SqlQuery<Look>(
            $"SELECT coalesce(max(id), 0) AS entry_id, pg_snapshot_xmax(pg_current_snapshot())::text::bigint AS transaction FROM audit_entries").SingleAsync(ct);
        return (seen.EntryId, seen.Transaction);
    }

    public Task<bool> AreOverBeforeAsync(long transaction, CancellationToken ct) =>
        db.Database.SqlQuery<bool>($"SELECT pg_snapshot_xmin(pg_current_snapshot())::text::bigint >= {transaction} AS \"Value\"").SingleAsync(ct);

    private sealed record Look(long EntryId, long Transaction);
}

internal sealed class AuditCopyConfiguration : IEntityTypeConfiguration<AuditCopy>
{
    public void Configure(EntityTypeBuilder<AuditCopy> builder)
    {
        builder.ToTable("audit_copy", t => t.HasCheckConstraint("ck_audit_copy_one_row", $"id = {AuditCopy.OnlyId}"));
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.StorageHash).HasMaxLength(64);
    }
}
