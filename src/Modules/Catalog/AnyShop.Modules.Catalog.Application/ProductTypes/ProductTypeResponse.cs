using AnyShop.Modules.Catalog.Domain.ProductTypes;

namespace AnyShop.Modules.Catalog.Application.ProductTypes;

public sealed record ProductTypeResponse(
    Guid Id, string Name, string TrackingMode, IReadOnlyList<AttributeDefinition> Attributes)
{
    internal static ProductTypeResponse From(ProductType type) =>
        new(type.Id, type.Name, type.TrackingMode.ToString(), type.Attributes);
}
