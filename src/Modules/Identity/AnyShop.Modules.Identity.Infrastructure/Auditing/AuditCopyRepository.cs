using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Identity.Infrastructure.Auditing;

internal sealed class AuditCopyRepository(AnyShopDbContext db) : IAuditCopyRepository
{
    public async Task<AuditCopy> GetAsync(CancellationToken ct) =>
        await db.Set<AuditCopy>().SingleOrDefaultAsync(ct) ?? db.Add(AuditCopy.Begin()).Entity;
}

internal sealed class AuditCopyConfiguration : IEntityTypeConfiguration<AuditCopy>
{
    public void Configure(EntityTypeBuilder<AuditCopy> builder)
    {
        builder.ToTable("audit_copy", t => t.HasCheckConstraint("ck_audit_copy_one_row", $"id = {AuditCopy.OnlyId}"));
        builder.Property(c => c.Id).ValueGeneratedNever();
    }
}
