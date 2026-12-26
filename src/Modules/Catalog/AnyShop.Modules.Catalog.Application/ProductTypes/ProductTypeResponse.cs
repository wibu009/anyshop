using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Domain.ProductTypes;

namespace AnyShop.Modules.Catalog.Application.ProductTypes;

public sealed record ProductTypeResponse(
    Guid Id, string Key, string Name, string TrackingMode, IReadOnlyList<AttributeDefinition> Attributes, bool IsArchived, decimal TaxRate,
    IReadOnlyList<OptionDefinition> Options, IReadOnlyList<ExtraGroup> Extras, bool IsIngredient, UnitOfMeasure Unit, int WarrantyMonths);
