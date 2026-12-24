using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Locations;

public sealed class Location
{
    /// <summary>
    /// Where goods are between two locations (rule 3.7). It is a location like any other for the ledger, the average cost and
    /// the books, so they always add up. But nobody works there, and nothing can be sold there.
    /// </summary>
    public static readonly Guid InTransitId = new("00000000-0000-0000-0000-000000000001");

    private Location()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>For the receipts. A shop with one location can write it into the text of the receipt instead.</summary>
    public string? Address { get; private set; }

    /// <summary>Where it is on the map. Both or none.</summary>
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }

    /// <summary>The web shop sells the stock of this location. Only one location does.</summary>
    public bool SellsOnline { get; private set; }

    /// <summary>The name from the settings of the server. With it, a new name does not make the server create the location again.</summary>
    public string? SeededAs { get; private set; }

    /// <summary>Nothing new happens there. What happened stays in the history, so a location is never deleted.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    public static Location Seed(string name) => new() { Id = Guid.CreateVersion7(), Name = name, SeededAs = name };

    public static Result<Location> Create(Guid id, string? name, string? address, double? latitude, double? longitude)
    {
        var location = new Location { Id = id };
        var changed = location.Change(name, address, latitude, longitude);
        return changed.IsSuccess ? location : changed.Error;
    }

    public Result Change(string? name, string? address, double? latitude, double? longitude)
    {
        var checks = new InputChecks();
        var (newName, newAddress) = (checks.Text(name, "name", "The name", 100), checks.OptionalText(address, "address", "The address", 300));
        checks.That(latitude is null == longitude is null && Math.Abs(latitude ?? 0) <= 90 && Math.Abs(longitude ?? 0) <= 180, "point", "This is no place on the map.");
        if (checks.Error is { } error)
        {
            return error;
        }

        (Name, Address, Latitude, Longitude) = (newName, newAddress, latitude, longitude);
        return Result.Success;
    }

    public void SellOnline(bool sellsOnline) => SellsOnline = sellsOnline;

    public void Close(DateTimeOffset now) => ClosedAt ??= now;

    public void OpenAgain() => ClosedAt = null;
}
