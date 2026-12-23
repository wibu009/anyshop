using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Shop.GetKinds;

/// <summary>The kinds of products in the web shop, with what customers can filter by.</summary>
[Public]
public sealed record GetKindsQuery : IQuery<IReadOnlyList<KindResponse>>;

public sealed record KindResponse(string Key, string Name, int Products, IReadOnlyList<FilterResponse> Filters);

/// <param name="Key">What to send back, together with one of the values.</param>
public sealed record FilterResponse(string Key, string Name, IReadOnlyList<string> Values);
