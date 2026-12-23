using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Pricing;

/// <summary>
/// Divides an amount without losing or inventing money. Each part is the difference between two rounded running
/// totals, so all parts add up exactly, and no part is negative or larger than what it belongs to
/// (rules 1.5 and 1.6).
/// </summary>
internal static class Proration
{
    /// <summary>The part of the amount that belongs to the first <paramref name="done"/> of <paramref name="whole"/>.</summary>
    public static decimal UpTo(decimal amount, decimal done, decimal whole, Currency currency) =>
        whole == 0 ? 0 : currency.Round(amount * done / whole);

    public static decimal Between(decimal amount, decimal from, decimal to, decimal whole, Currency currency) =>
        UpTo(amount, to, whole, currency) - UpTo(amount, from, whole, currency);
}
