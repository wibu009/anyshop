namespace AnyShop.Modules.Inventory.Application.Locations.GetLocations;

/// <param name="IsClosed">Only for the history. Nothing new can happen there.</param>
public sealed record LocationResponse(Guid Id, string Name, bool SellsOnline, string? Address, bool IsClosed, double? Latitude, double? Longitude);
