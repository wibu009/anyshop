namespace AnyShop.Modules.Inventory.Application.Locations.GetLocations;

public sealed record LocationResponse(Guid Id, string Name, bool SellsOnline);
