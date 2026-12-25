namespace AnyShop.Modules.Inventory.Contracts;

public sealed record MapPoint(double Latitude, double Longitude);

/// <param name="Address">Null if nobody wrote one down.</param>
/// <param name="Point">Null if nobody marked it on the map.</param>
public sealed record PlaceInfo(string Name, string? Address, MapPoint? Point, bool IsClosed = false);
