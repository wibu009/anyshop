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

    /// <summary>The end of the address, as the lists of the country write it. Carriers need it exactly.</summary>
    public string? Ward { get; private set; }
    public string? Province { get; private set; }
    public string? Note { get; private set; }

    /// <summary>The door on the map, if the customer showed it. Both or none.</summary>
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public DateTimeOffset? RemovedAt { get; private set; }

    public static OrderContact Create(Guid orderId, ContactDetails details) =>
        new()
        {
            OrderId = orderId, Name = details.Name, Phone = details.Phone, PhoneKey = KeyOf(details.Phone), Email = details.Email,
            Address = details.Address, Note = details.Note, Ward = details.Ward, Province = details.Province,
        };

    public static string KeyOf(string? phone)
    {
        var digits = string.Concat((phone ?? "").Where(char.IsAsciiDigit));
        return digits.Length <= 9 ? digits : digits[^9..];
    }

    /// <summary>The address without its ward and province.</summary>
    public string? Street => Address is not null && Ward is not null && Address.EndsWith(EndOf(Ward, Province), StringComparison.Ordinal) ? Address[..^EndOf(Ward, Province).Length] : Address;

    public static string Join(string street, string ward, string province) => street + EndOf(ward, province);

    /// <summary>Somebody in the shop made the address complete, for example on the phone.</summary>
    /// <returns>Whether it is another one. The door on the map belonged to the old one.</returns>
    public bool CorrectAddress(string street, string ward, string province)
    {
        var address = Join(street, ward, province);
        if (address == Address && ward == Ward && province == Province)
        {
            return false;
        }

        (Address, Ward, Province, Latitude, Longitude) = (address, ward, province, null, null);
        return true;
    }

    private static string EndOf(string ward, string? province) => $", {ward}, {province}";

    public void ShowDoor(double latitude, double longitude) => (Latitude, Longitude) = (latitude, longitude);

    public void Remove(DateTimeOffset now) =>
        (Name, Phone, PhoneKey, Email, Address, Ward, Province, Note, Latitude, Longitude, RemovedAt) = ("Removed", "", "", null, null, null, null, null, null, null, RemovedAt ?? now);
}
