namespace AnyShop.Modules.Configuration.Contracts;

/// <param name="Title">What the item is, for example <c>Product type "Book"</c>.</param>
/// <param name="Lines">Every property before and after. Empty if the item is too broken to read.</param>
/// <param name="Warnings">Consequences that are easy to miss.</param>
public sealed record ItemDescription(string Title, IReadOnlyList<DescriptionLine> Lines, IReadOnlyList<string> Warnings);

public sealed record DescriptionLine(string Label, string? Before, string? After);
