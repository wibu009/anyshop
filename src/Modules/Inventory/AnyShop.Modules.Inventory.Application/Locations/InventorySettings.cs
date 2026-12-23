namespace AnyShop.Modules.Inventory.Application.Locations;

/// <param name="Locations">Locations the application itself needs. They are created on the first run.</param>
public sealed record InventorySettings(IReadOnlyList<string> Locations);
