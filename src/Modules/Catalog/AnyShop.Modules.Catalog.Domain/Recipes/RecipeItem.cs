namespace AnyShop.Modules.Catalog.Domain.Recipes;

/// <summary>
/// One ingredient of something that is made to order, or of an extra such as a topping (rule 2.15). The extra belongs to the
/// product type, so its recipe counts for every product of the type.
/// </summary>
public sealed class RecipeItem
{
    private RecipeItem()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>What is made. Empty for an extra.</summary>
    public Guid? VariantId { get; private set; }
    public Guid? ProductTypeId { get; private set; }

    /// <summary>For example <c>topping/pearls</c>.</summary>
    public string? ExtraId { get; private set; }
    public Guid IngredientId { get; private set; }

    /// <summary>For one piece, counted like the stock of the ingredient.</summary>
    public decimal Amount { get; private set; }
    public int Position { get; private set; }

    public static RecipeItem ForVariant(Guid variantId, Guid ingredientId, decimal amount, int position) =>
        new() { Id = Guid.CreateVersion7(), VariantId = variantId, IngredientId = ingredientId, Amount = amount, Position = position };

    public static RecipeItem ForExtra(Guid productTypeId, string extraId, Guid ingredientId, decimal amount, int position) =>
        new() { Id = Guid.CreateVersion7(), ProductTypeId = productTypeId, ExtraId = extraId, IngredientId = ingredientId, Amount = amount, Position = position };
}
