using System.Net.Mail;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.Online.Places;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online;

public sealed record ContactInput(string? Name, string? Phone, string? Email, string? Address, string? Note, string? Ward = null, string? Province = null)
{
    /// <summary>Only the address itself. A name or a comment around it could carry the words of a stranger to somebody else.</summary>
    internal static bool IsPlainAddress(string email) =>
        MailAddress.TryCreate(email, out var parsed) && parsed.Address == email && email.All(c => !char.IsWhiteSpace(c) && c is not ('"' or '(' or ')' or '<' or '>')) && parsed.User.All(char.IsAscii);

    internal static void CheckPlace(string? province, string? ward, string field, InputChecks checks) =>
        checks.That(province is not null && ward is not null && PlaceList.Has(province, ward), field, "Choose a ward of this province from the list.");

    /// <returns>The clean details. Only use them if the checks found no error.</returns>
    internal ContactDetails Read(DeliveryMethod? delivery, InputChecks checks)
    {
        var phone = checks.Text(Phone, "contact.phone", "The phone number", 20);
        checks.That(PhoneNumber.IsValid(phone), "contact.phone", "This is not a phone number.");
        var email = checks.OptionalText(Email, "contact.email", "The email", 254);
        checks.That(email is null || IsPlainAddress(email), "contact.email", "This is not an email address.");
        var address = checks.OptionalText(Address, "contact.address", "The address", 500);
        var hasPlace = delivery == DeliveryMethod.Delivery && !string.IsNullOrEmpty(Ward ?? Province);
        // With a ward and a province, the rest can be as short as a number of a house.
        checks.That(delivery != DeliveryMethod.Delivery || address?.Length >= (hasPlace ? 1 : 5), "contact.address", "Where should the order go?");
        if (hasPlace)
        {
            CheckPlace(Province, Ward, "contact.ward", checks);
            address = checks.Text(OrderContact.Join(address ?? "", Ward ?? "", Province ?? ""), "contact.address", "The address", 500);
        }

        return new ContactDetails(checks.Text(Name, "contact.name", "The name", 100), phone, email,
            delivery == DeliveryMethod.Delivery ? address : null, checks.OptionalText(Note, "contact.note", "The note", 500), hasPlace ? Ward : null, hasPlace ? Province : null);
    }
}
