using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Products.GetProducts;

public sealed record GetProductsQuery : IQuery<IReadOnlyList<ProductResponse>>;
