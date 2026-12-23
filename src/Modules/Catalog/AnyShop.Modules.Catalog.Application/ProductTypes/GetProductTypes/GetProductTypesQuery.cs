using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.ProductTypes.GetProductTypes;

[SignedIn]
public sealed record GetProductTypesQuery : IQuery<IReadOnlyList<ProductTypeResponse>>;
