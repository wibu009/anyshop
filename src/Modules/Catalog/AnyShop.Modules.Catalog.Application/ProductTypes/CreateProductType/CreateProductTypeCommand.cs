using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Catalog.Domain.ProductTypes;

namespace AnyShop.Modules.Catalog.Application.ProductTypes.CreateProductType;

public sealed record CreateProductTypeCommand(string? Name, List<NewAttribute>? Attributes) : ICommand<ProductTypeResponse>;
