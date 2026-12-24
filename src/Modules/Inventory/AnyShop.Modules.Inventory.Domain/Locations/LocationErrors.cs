using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Locations;

public static class LocationErrors
{
    public static readonly Error NotChosen = Error.InvalidField("locationId", "Choose a location.");

    public static readonly Error NotYours = Error.Forbidden("Your account does not work at this location.");

    public static readonly Error NotFound = Error.NotFound("This location does not exist.");

    public static readonly Error Closed = Error.Conflict("location_closed", "This location is closed.");

    public static readonly Error NameTaken = Error.InvalidField("name", "Another location has this name.");

    public static readonly Error IdTaken = Error.Conflict("request_id_reused", "This ID was already used for a request with different content. Nothing new was saved.");

    public static Error StillInUse(string reason) => Error.Conflict("location_in_use", reason);
}
