using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.ProductTypes.GetProductTypes;

public sealed record GetProductTypesQuery : IQuery<IReadOnlyList<ProductTypeResponse>>;
