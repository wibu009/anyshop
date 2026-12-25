using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Catalog.Domain.Recipes;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Catalog.Application.Recipes;

/// <summary>Says what a variant or an extra is made of. Later sales use it, and past ones stay as they are.</summary>
/// <param name="VariantId">What is made, or empty for an extra.</param>
/// <param name="ExtraId">For example <c>topping/pearls</c>, for every product of the type.</param>
/// <param name="Items">Everything it is made of. Empty for nothing.</param>
[Requires(Permission.ManageProducts)]
public sealed record SaveRecipeCommand(Guid? VariantId, Guid? ProductTypeId, string? ExtraId, List<RecipeInput>? Items) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"recipe:{VariantId ?? ProductTypeId}:{ExtraId}";
}

public sealed record RecipeInput(Guid IngredientId, decimal? Amount);

internal sealed class SaveRecipeCommandHandler(IRecipeRepository recipes, IProductRepository products, IProductTypeRepository types, IAuditLog audit) : ICommandHandler<SaveRecipeCommand, Guid>
{
    private const int MaxItems = 50;

    public async Task<Result<Guid>> HandleAsync(SaveRecipeCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(command.VariantId is not null ^ (command.ProductTypeId is not null && command.ExtraId is not null), "variantId", "A recipe is either for a product or for an extra.");
        var items = checks.Items(command.Items, "items");
        checks.That(command.Items is not null && items.Count <= MaxItems, "items", $"A recipe can have at most {MaxItems} ingredients.");
        checks.That(items.DistinctBy(i => i.IngredientId).Count() == items.Count, "items", "An ingredient appears twice. Change its amount instead.");
        foreach (var (index, item) in items.Take(MaxItems).Index())
        {
            Quantity.Check(checks, item.Amount, $"items.{index}.amount");
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        ProductType? type = null;
        if (command.ProductTypeId is { } typeId)
        {
            type = await types.LockAsync(typeId, ct);
            if (type is null || !type.Extras.Any(g => g.Items.Any(i => $"{g.Key}/{i.Key}" == command.ExtraId)))
            {
                return RecipeErrors.ExtraNotFound;
            }

            if (type.TrackingMode != TrackingMode.None)
            {
                return RecipeErrors.NotMade;
            }
        }

        // Sales lock what they sell and all of its ingredients, so none of them sees half of a recipe.
        var made = type is null ? [command.VariantId!.Value] : await products.GetVariantIdsAsync([type.Key], ct);
        var locked = (await products.LockVariantsAsync([.. made.Concat(items.Select(i => i.IngredientId)).Distinct()], ct)).ToDictionary(v => v.Id);
        if (command.VariantId is { } variantId && (!locked.TryGetValue(variantId, out var variant) || variant.Product.Type.TrackingMode is not (TrackingMode.None or TrackingMode.Bundle)))
        {
            return RecipeErrors.NotMade;
        }

        foreach (var item in items)
        {
            if (!locked.TryGetValue(item.IngredientId, out var ingredient))
            {
                return ProductErrors.VariantInRequestNotFound;
            }

            if (ingredient.Product.Type.TrackingMode is not (TrackingMode.Quantity or TrackingMode.Batch))
            {
                return RecipeErrors.NotAnIngredient(ingredient.Product.Name);
            }

            if (ingredient.Product.Type.Unit == UnitOfMeasure.Piece && !Quantity.IsWhole(item.Amount!.Value))
            {
                return Error.InvalidField("items", $"\"{ingredient.Product.Name}\" is counted by pieces, so its amount is a whole number, without dots or commas.");
            }
        }

        var old = type is null ? await recipes.GetForVariantAsync(command.VariantId!.Value, ct) : await recipes.GetForExtraAsync(type.Id, command.ExtraId!, ct);
        recipes.Replace(old, items.Select((i, position) => type is null
            ? RecipeItem.ForVariant(command.VariantId!.Value, i.IngredientId, i.Amount!.Value, position) : RecipeItem.ForExtra(type.Id, command.ExtraId!, i.IngredientId, i.Amount!.Value, position)));
        audit.Record(new AuditEvent("recipe.changed", type is null ? "Variant" : "ProductType", (command.VariantId ?? type!.Id).ToString(),
            type is null ? $"Changed what {locked[command.VariantId!.Value].Sku} is made of" : $"Changed what the extra {command.ExtraId} of \"{type.Name}\" is made of")
        {
            Before = old.Select(i => new { i.IngredientId, i.Amount }), After = items.Select(i => new { i.IngredientId, i.Amount }),
        });
        return command.VariantId ?? type!.Id;
    }
}

internal static class RecipeErrors
{
    public static readonly Error ExtraNotFound = Error.NotFound("This extra does not exist any more.");

    public static readonly Error NotMade = Error.Conflict("not_made", "Only a bundle or something that is made to order has parts.");

    public static readonly Error Changed = Error.Conflict("recipe_changed", "Somebody changed the recipe in this moment. Try again.");

    public static Error NotAnIngredient(string name) =>
        Error.Conflict("not_an_ingredient", $"\"{name}\" is not counted by pieces, so it cannot be an ingredient.");
}
