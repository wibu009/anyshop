namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>Personal details for people who do not need them in full.</summary>
internal static class Mask
{
    /// <summary>The last three digits are enough to compare with what a customer says.</summary>
    public static string Phone(string phone) => phone.Length <= 3 ? phone : $"{new string('•', 6)}{phone[^3..]}";
}
