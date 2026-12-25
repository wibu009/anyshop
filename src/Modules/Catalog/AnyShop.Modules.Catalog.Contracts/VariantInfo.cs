using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Contracts;

/// <param name="Options">For people, for example <c>Size: M, Color: Red</c>. Empty if the product has no options.</param>
/// <param name="TaxRate">A percentage. A setting of the shop says whether prices contain it (rule 1.4).</param>
/// <param name="Price">The normal price. What customers pay now is <see cref="CounterPrice"/> or <see cref="WebPrice"/>.</param>
/// <param name="HasSerials">Every piece has its own serial number and cost.</param>
/// <param name="IsOnline">Customers of the web shop see the product.</param>
/// <param name="IsArchived">No longer bought in. What is left can still be sold and returned.</param>
public sealed record VariantInfo(
    Guid Id, string ProductName, string Sku, decimal Price, decimal AverageCost, string Options, decimal TaxRate, bool HasSerials,
    bool IsArchived, bool IsOnline)
{
    /// <summary>False for what is made when somebody orders it. Then it never moves in the stock and is never sold out.</summary>
    public bool HasStock { get; init; } = true;

    /// <summary>What a customer can choose for one piece.</summary>
    public IReadOnlyList<ExtraGroupInfo> Extras { get; init; } = [];

    /// <summary>What one piece is made of, without extras (rule 2.15).</summary>
    public IReadOnlyList<IngredientInfo> Recipe { get; init; } = [];

    /// <summary>What the extras are made of, by their ID.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<IngredientInfo>> ExtraRecipes { get; init; } = new Dictionary<string, IReadOnlyList<IngredientInfo>>();

    /// <summary>Only used to make other things. Nobody sells it.</summary>
    public bool IsIngredient { get; init; }

    public IEnumerable<IngredientInfo> UsedFor(IEnumerable<string> extraIds) => Recipe.Concat(extraIds.SelectMany(id => ExtraRecipes.GetValueOrDefault(id) ?? []));

    /// <summary>What the ingredients of one piece cost now.</summary>
    public decimal IngredientCost(IEnumerable<string> extraIds) => UnitCost.Round(UsedFor(extraIds).Sum(i => i.Amount * i.UnitCost));

    /// <summary>It is made for the customer, who can say how.</summary>
    public bool TakesNote => !HasStock || Extras.Count > 0;

    public Guid ProductId { get; init; }

    /// <summary>The key of the product type.</summary>
    public string Kind { get; init; } = "";

    /// <summary>What one piece weighs, in grams. Empty if nobody knows it.</summary>
    public int? Weight { get; init; }

    /// <summary>What one piece costs at the counter. Lower than the normal price during a sale (rule 2.7).</summary>
    public decimal CounterPrice { get; init; } = Price;

    /// <summary>What one piece costs in the web shop.</summary>
    public decimal WebPrice { get; init; } = Price;

    /// <summary>The product with its options, for messages.</summary>
    public string Label => Options.Length > 0 ? $"{ProductName} ({Options})" : ProductName;
}
