namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>What a customer chooses for one piece while buying it, such as a topping or less ice (rule 2.14).</summary>
/// <param name="Required">The customer has to choose something.</param>
/// <param name="Most">How many things of this group one piece can have.</param>
public sealed record ExtraGroupInfo(string Key, string Name, bool Required, int Most, IReadOnlyList<ExtraInfo> Items);

/// <param name="Price">What it adds to the price of one piece.</param>
public sealed record ExtraInfo(string Key, string Name, decimal Price);
