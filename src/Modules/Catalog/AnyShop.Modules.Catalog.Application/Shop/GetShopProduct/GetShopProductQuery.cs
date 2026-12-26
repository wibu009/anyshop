using System.Collections.ObjectModel;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;

namespace AnyShop.Modules.Catalog.Application.Shop.GetShopProduct;

[Public]
public sealed record GetShopProductQuery(string Slug) : IQuery<ShopProductResponse>;

/// <param name="Rating">What customers say. Empty without reviews.</param>
/// <param name="TakesNote">It is made for the customer, who can say how.</param>
/// <param name="Options">What the customer has to choose, in the order of the product type.</param>
public sealed record ShopProductResponse(
    Guid Id, string Slug, string Name, string Description, string KindKey, string Kind, IReadOnlyList<Guid> ImageIds, IReadOnlyList<ShopFact> Facts,
    IReadOnlyList<ShopOption> Options, IReadOnlyList<ShopVariant> Variants,
    IReadOnlyList<ExtraGroupInfo> Extras, bool TakesNote, UnitOfMeasure Unit, ProductRating? Rating);

public sealed record ShopFact(string Name, string Value);

public sealed record ShopOption(string Key, string Name, IReadOnlyList<string> Values);

/// <param name="RegularPrice">What it costs without the sale. Empty if it is not cheaper now.</param>
/// <param name="Available">At most as many as one customer can order, because the stock is a secret of the shop.</param>
/// <param name="Steps">What it costs for everybody who buys more. The smallest quantity first.</param>
/// <param name="ExpectedOn">There is nothing left, but customers can order it now, and the goods should come on this day.</param>
/// <param name="IsLimited">There is less than one customer can order. Otherwise "only 3 left" would be wrong.</param>
public sealed record ShopVariant(Guid Id, IReadOnlyDictionary<string, string> Options, decimal Price, decimal? RegularPrice, decimal Available, bool IsLimited, IReadOnlyList<ShopPart> Parts, DateOnly? ExpectedOn, IReadOnlyList<ShopStep> Steps);

/// <summary>From this quantity on, counted over all variants, each one costs less (rule 2.18).</summary>
public sealed record ShopStep(decimal From, decimal Price);

/// <summary>What is in one bundle (rule 2.17).</summary>
public sealed record ShopPart(string Name, decimal Amount);
