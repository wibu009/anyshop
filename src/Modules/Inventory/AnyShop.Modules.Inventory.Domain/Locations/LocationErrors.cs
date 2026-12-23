using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Locations;

public static class LocationErrors
{
    public static readonly Error NotChosen = Error.InvalidField("locationId", "Choose a location.");

    public static readonly Error NotYours = Error.Forbidden("Your account does not work at this location.");
}
