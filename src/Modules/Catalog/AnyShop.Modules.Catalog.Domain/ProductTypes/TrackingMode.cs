using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

public enum TrackingMode
{
    Quantity,

    /// <summary>Every piece has a serial number, such as a phone.</summary>
    Serial,
}
