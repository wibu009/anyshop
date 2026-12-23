using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Locations;

public static class LocationErrors
{
    public static readonly Error NotChosen = Error.InvalidField("locationId", "Choose a location.");
}
