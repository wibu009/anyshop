using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

public enum TrackingMode
{
    Quantity,

    /// <summary>A quantity too, but everything that arrives has a batch and an expiry date, such as food and medicine (rule 2.16).</summary>
    Batch,

    /// <summary>Every piece has a serial number, such as a phone.</summary>
    Serial,

    /// <summary>Made when somebody orders it, such as a coffee, or a service. There is no stock, so it is never sold out (rule 2.13).</summary>
    None,

    /// <summary>Several products for one price, such as a gift box. It has no stock of its own: selling it takes its parts (rule 2.17).</summary>
    Bundle,
}
