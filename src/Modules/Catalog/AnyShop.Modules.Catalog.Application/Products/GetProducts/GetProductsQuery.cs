using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Products.GetProducts;

[SignedIn]
public sealed record GetProductsQuery : IQuery<IReadOnlyList<ProductResponse>>;
