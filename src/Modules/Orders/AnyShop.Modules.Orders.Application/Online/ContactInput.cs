using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online;

public sealed record ContactInput(string? Name, string? Phone, string? Email, string? Address, string? Note)
{
    /// <returns>The clean details. Only use them if the checks found no error.</returns>
    internal ContactDetails Read(DeliveryMethod? delivery, InputChecks checks)
    {
        var phone = checks.Text(Phone, "contact.phone", "The phone number", 20);
        var digits = phone.Count(char.IsAsciiDigit);
        checks.That(digits is >= 8 and <= 15 && phone.All(c => char.IsAsciiDigit(c) || c is '+' or ' ' or '-' or '.' or '(' or ')'), "contact.phone",
            "This is not a phone number.");
        var email = checks.OptionalText(Email, "contact.email", "The email", 254);
        checks.That(email is null || (email.Contains('@') && !email.Any(char.IsWhiteSpace)), "contact.email", "This is not an email address.");
        var address = checks.OptionalText(Address, "contact.address", "The address", 500);
        checks.That(delivery != DeliveryMethod.Delivery || address is { Length: >= 5 }, "contact.address", "Where should the order go?");
        return new ContactDetails(checks.Text(Name, "contact.name", "The name", 100), phone, email,
            delivery == DeliveryMethod.Delivery ? address : null, checks.OptionalText(Note, "contact.note", "The note", 500));
    }
}
