namespace AnyShop.Modules.Orders.Domain.Online;

/// <summary>
/// The personal details of a customer. They are apart from the order, so they can be removed while the order stays
/// (rule 10.2).
/// </summary>
public sealed class OrderContact
{
    private OrderContact()
    {
    }

    public Guid OrderId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Phone { get; private set; } = null!;

    /// <summary>The last digits, so 0912… and +84 912… are the same person.</summary>
    public string PhoneKey { get; private set; } = null!;
    public string? Email { get; private set; }
    public string? Address { get; private set; }
    public string? Note { get; private set; }

    /// <summary>The door on the map, if the customer showed it. Both or none.</summary>
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public DateTimeOffset? RemovedAt { get; private set; }

    public static OrderContact Create(Guid orderId, ContactDetails details) =>
        new()
        {
            OrderId = orderId, Name = details.Name, Phone = details.Phone, PhoneKey = KeyOf(details.Phone), Email = details.Email,
            Address = details.Address, Note = details.Note,
        };

    public static string KeyOf(string? phone)
    {
        var digits = string.Concat((phone ?? "").Where(char.IsAsciiDigit));
        return digits.Length <= 9 ? digits : digits[^9..];
    }

    public void ShowDoor(double latitude, double longitude) => (Latitude, Longitude) = (latitude, longitude);

    public void Remove(DateTimeOffset now) =>
        (Name, Phone, PhoneKey, Email, Address, Note, Latitude, Longitude, RemovedAt) = ("Removed", "", "", null, null, null, null, null, RemovedAt ?? now);
}
