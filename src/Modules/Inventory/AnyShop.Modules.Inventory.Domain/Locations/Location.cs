namespace AnyShop.Modules.Inventory.Domain.Locations;

public sealed class Location
{
    private Location()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    public static Location Create(string name) => new() { Id = Guid.CreateVersion7(), Name = name };
}
