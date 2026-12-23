using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Locations.GetLocations;

public sealed record GetLocationsQuery : IQuery<IReadOnlyList<LocationResponse>>;
