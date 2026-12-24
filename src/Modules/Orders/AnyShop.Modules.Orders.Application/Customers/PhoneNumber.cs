namespace AnyShop.Modules.Orders.Application.Customers;

/// <summary>People write them in many ways, so only what cannot be one is refused.</summary>
internal static class PhoneNumber
{
    public static bool IsValid(string phone) =>
        phone.Count(char.IsAsciiDigit) is >= 8 and <= 15 && phone.All(c => char.IsAsciiDigit(c) || c is '+' or ' ' or '-' or '.' or '(' or ')');
}
