using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.ProductTypes;

namespace AnyShop.Modules.Catalog.Application.ProductTypes;

internal static class Extras
{
    /// <summary>For other modules and for the web shop.</summary>
    public static IReadOnlyList<ExtraGroupInfo> DescribeExtras(this ProductType type) =>
        [.. type.Extras.Select(g => new ExtraGroupInfo(g.Key, g.Name, g.Required, g.Most, [.. g.Items.Select(i => new ExtraInfo(i.Key, i.Name, i.Price))]))];
}
