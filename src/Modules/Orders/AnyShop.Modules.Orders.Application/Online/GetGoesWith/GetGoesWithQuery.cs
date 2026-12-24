using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.GetGoesWith;

/// <summary>What other customers bought together with something. The most common one comes first.</summary>
/// <param name="VariantIds">What the customer looks at, or has in the cart.</param>
[Public]
public sealed record GetGoesWithQuery(IReadOnlyList<Guid> VariantIds) : IQuery<IReadOnlyList<Guid>>;
