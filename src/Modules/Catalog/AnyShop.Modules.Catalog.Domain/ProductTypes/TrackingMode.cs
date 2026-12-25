using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

public enum TrackingMode
{
    Quantity,

    /// <summary>Every piece has a serial number, such as a phone.</summary>
    Serial,

    /// <summary>Made when somebody orders it, such as a coffee, or a service. There is no stock, so it is never sold out (rule 2.13).</summary>
    None,
}
