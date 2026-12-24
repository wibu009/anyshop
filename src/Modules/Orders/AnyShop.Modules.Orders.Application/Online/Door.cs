using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Application.Online;

internal static class Door
{
    public static readonly Error NoPlace = Error.InvalidField("point", "This is no place on the map.");

    public static bool IsOnEarth(double? latitude, double? longitude) => latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180;
}
