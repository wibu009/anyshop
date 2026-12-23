namespace AnyShop.Modules.Inventory.Domain.Locations;

public sealed class Location
{
    private Location()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>The web shop sells the stock of this location. Only one location does.</summary>
    public bool SellsOnline { get; private set; }

    public static Location Create(string name) => new() { Id = Guid.CreateVersion7(), Name = name };

    public void SellOnline(bool sellsOnline) => SellsOnline = sellsOnline;
}
