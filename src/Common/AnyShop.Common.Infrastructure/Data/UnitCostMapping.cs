using AnyShop.Common.Domain;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Common.Infrastructure.Data;

public static class UnitCostMapping
{
    public static PropertyBuilder<decimal> HasUnitCostPrecision(this PropertyBuilder<decimal> property) =>
        property.HasPrecision(28, UnitCost.Decimals);
}
