using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Accounting.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Accounting.Infrastructure.Invoices;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices");
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.OrderNumber).HasMaxLength(30);
        builder.Property(i => i.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.Content).HasJsonColumn();
        builder.Property(i => i.CoveredReturnIds).HasJsonColumn();
        builder.Property(i => i.Problem).HasMaxLength(Invoice.MostLetters);
        builder.Property(i => i.Form).HasMaxLength(20);
        builder.Property(i => i.Series).HasMaxLength(20);
        builder.Property(i => i.Number).HasMaxLength(50);
        builder.Property(i => i.LookupCode).HasMaxLength(100);
        builder.Property(i => i.TaxOfficeCode).HasMaxLength(100);
        builder.HasIndex(i => i.OrderId);
        builder.HasIndex(i => i.CreatedAt);
        builder.HasIndex(i => i.Status).HasFilter("status IN ('Waiting', 'Refused')");
        builder.HasIndex(i => i.ReturnId).IsUnique();
        // An order never has two first invoices, and an invoice is replaced once.
        builder.HasIndex(i => i.OrderId, "ix_invoices_one_original").IsUnique().HasFilter("kind = 'Original' AND status <> 'Dropped'");
        builder.HasIndex(i => i.RefersToId, "ix_invoices_one_replacement").IsUnique().HasFilter("kind = 'Replacement' AND status <> 'Dropped'");
        builder.HasOne<Invoice>().WithMany().HasForeignKey(i => i.RefersToId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InvoiceAccount>().WithMany().HasForeignKey(i => i.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasActor(i => i.Actor);
    }
}

internal sealed class InvoiceAccountConfiguration : IEntityTypeConfiguration<InvoiceAccount>
{
    public void Configure(EntityTypeBuilder<InvoiceAccount> builder)
    {
        builder.ToTable("invoice_accounts");
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Provider).HasMaxLength(20);
        builder.Property(a => a.Environment).HasMaxLength(20);
        builder.Property(a => a.UserName).HasMaxLength(50);
        builder.Property(a => a.Form).HasMaxLength(20);
        builder.Property(a => a.Series).HasMaxLength(20);
        builder.Property(a => a.Secret).HasMaxLength(1000);
        builder.Property(a => a.Problem).HasMaxLength(300);
        builder.HasIndex(a => new { a.Provider, a.Environment, a.UserName }).IsUnique();
    }
}

internal sealed class InvoiceRepository(AnyShopDbContext db) : IInvoiceRepository
{
    public Task<Invoice?> FindAsync(Guid id, CancellationToken ct) => db.Set<Invoice>().SingleOrDefaultAsync(i => i.Id == id, ct);

    public async Task<IReadOnlyList<Invoice>> ListAsync(Guid orderId, CancellationToken ct) => await db.Set<Invoice>().Where(i => i.OrderId == orderId).OrderBy(i => i.CreatedAt).ThenBy(i => i.Id).ToListAsync(ct);

    public Task<InvoiceAccount?> FindAccountAsync(CancellationToken ct) => db.Set<InvoiceAccount>().SingleOrDefaultAsync(a => a.RemovedAt == null, ct);

    public Task<InvoiceAccount?> FindAccountAsync(string provider, string environment, string userName, CancellationToken ct) =>
        db.Set<InvoiceAccount>().SingleOrDefaultAsync(a => a.Provider == provider && a.Environment == environment && a.UserName == userName, ct);

    public Task<bool> AnyRefusedAsync(CancellationToken ct) => db.Set<Invoice>().AnyAsync(i => i.Status == InvoiceStatus.Refused, ct);

    public void Add(Invoice invoice) => db.Add(invoice);

    public void Add(InvoiceAccount account) => db.Add(account);
}
