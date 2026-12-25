namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>
/// Something that a customer chooses while buying, such as a topping. Other than an option, it makes no variants, so it has
/// no SKU and no stock of its own (rule 2.14).
/// </summary>
/// <param name="Most">How many things of this group one piece can have.</param>
public sealed record ExtraGroup(string Key, string Name, bool Required, int Most, IReadOnlyList<Extra> Items);

/// <param name="Price">What it adds to the price of one piece.</param>
public sealed record Extra(string Key, string Name, decimal Price);

/// <summary>What the configuration says about a group, before it is checked.</summary>
public sealed record NewExtraGroup(string? Key, string? Name, bool Required = false, int? Most = null, IReadOnlyList<NewExtra>? Items = null);

public sealed record NewExtra(string? Key, string? Name, decimal? Price = null);
