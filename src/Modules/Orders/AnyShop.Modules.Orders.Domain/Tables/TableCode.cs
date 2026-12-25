using AnyShop.Modules.Orders.Domain.Tabs;

namespace AnyShop.Modules.Orders.Domain.Tables;

/// <summary>
/// What is printed on a table, so its guests can order with their phones (rule 5.24). It is no secret: everybody at the table
/// can take a picture of it. That is why it only opens the menu and asks, and a person at the counter decides.
/// </summary>
public sealed class TableCode
{
    private TableCode()
    {
    }

    public Guid Id { get; private set; }
    public Guid LocationId { get; private set; }

    /// <summary>The name that the tab of the table has.</summary>
    public string Name { get; private set; } = null!;
    public string NameKey { get; private set; } = null!;

    /// <summary>The part of the address that nobody can guess.</summary>
    public string Code { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>After somebody misused it, or the table is gone. The printed one does nothing any more.</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    public static TableCode Create(Guid locationId, string name, string code, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), LocationId = locationId, Name = name, NameKey = Tab.KeyOf(name), Code = code, CreatedAt = now };

    public void End(DateTimeOffset now) => EndedAt ??= now;
}
