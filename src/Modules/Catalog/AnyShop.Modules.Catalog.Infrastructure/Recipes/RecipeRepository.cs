using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Catalog.Domain.Recipes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Catalog.Infrastructure.Recipes;

internal sealed class RecipeRepository(AnyShopDbContext db) : IRecipeRepository
{
    public async Task<IReadOnlyList<RecipeItem>> GetForVariantAsync(Guid variantId, CancellationToken ct) =>
        await db.Set<RecipeItem>().Where(r => r.VariantId == variantId).OrderBy(r => r.Position).ToListAsync(ct);

    public async Task<IReadOnlyList<RecipeItem>> GetForExtraAsync(Guid productTypeId, string extraId, CancellationToken ct) =>
        await db.Set<RecipeItem>().Where(r => r.ProductTypeId == productTypeId && r.ExtraId == extraId).OrderBy(r => r.Position).ToListAsync(ct);

    public Task<bool> AnyForTypeAsync(Guid productTypeId, CancellationToken ct) =>
        db.Set<RecipeItem>().AnyAsync(r => r.ProductTypeId == productTypeId || db.Set<Variant>().Any(v => v.Product.ProductTypeId == productTypeId && (v.Id == r.VariantId || v.Id == r.IngredientId)), ct);

    public async Task<IReadOnlyList<string>> GetExtraIdsAsync(Guid productTypeId, CancellationToken ct) =>
        await db.Set<RecipeItem>().Where(r => r.ProductTypeId == productTypeId).Select(r => r.ExtraId!).Distinct().ToListAsync(ct);

    public void Replace(IEnumerable<RecipeItem> old, IEnumerable<RecipeItem> items)
    {
        db.RemoveRange(old);
        db.AddRange(items);
    }
}

internal sealed class RecipeItemConfiguration : IEntityTypeConfiguration<RecipeItem>
{
    public void Configure(EntityTypeBuilder<RecipeItem> builder)
    {
        builder.ToTable("recipe_items", t => t.HasCheckConstraint("ck_recipe_items_owner", "(variant_id IS NOT NULL AND product_type_id IS NULL AND extra_id IS NULL) OR (variant_id IS NULL AND product_type_id IS NOT NULL AND extra_id IS NOT NULL)"));
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.ExtraId).HasMaxLength(101);
        builder.HasOne<Variant>().WithMany().HasForeignKey(r => r.VariantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Variant>().WithMany().HasForeignKey(r => r.IngredientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductType>().WithMany().HasForeignKey(r => r.ProductTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}
