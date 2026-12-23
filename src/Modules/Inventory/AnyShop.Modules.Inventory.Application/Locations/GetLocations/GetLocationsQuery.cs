using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Locations.GetLocations;

[SignedIn]
public sealed record GetLocationsQuery : IQuery<IReadOnlyList<LocationResponse>>;
