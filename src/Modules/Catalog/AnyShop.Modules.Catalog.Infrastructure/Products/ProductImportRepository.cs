using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductImportRepository(AnyShopDbContext db) : IProductImportRepository
{
    public Task<ProductImport?> FindAsync(Guid id, CancellationToken ct) => db.Set<ProductImport>().SingleOrDefaultAsync(i => i.Id == id, ct);

    public void Add(ProductImport import) => db.Add(import);
}

internal sealed class ProductImportConfiguration : IEntityTypeConfiguration<ProductImport>
{
    public void Configure(EntityTypeBuilder<ProductImport> builder)
    {
        builder.ToTable("product_imports");
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.FileName).HasMaxLength(200);
        builder.Property(i => i.Fingerprint).HasMaxLength(64);
        builder.HasActor(i => i.Actor);
    }
}
