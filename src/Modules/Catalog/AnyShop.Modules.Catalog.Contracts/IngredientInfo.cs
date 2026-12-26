namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>What making one piece takes out of the stock (rule 2.15).</summary>
/// <param name="VariantId">The ingredient, which is counted like any other goods.</param>
/// <param name="UnitCost">Its average cost now.</param>
public sealed record IngredientInfo(Guid VariantId, decimal Amount, decimal UnitCost, string Name);
