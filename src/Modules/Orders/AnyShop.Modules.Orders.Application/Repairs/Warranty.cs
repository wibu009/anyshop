using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Orders.Application.Repairs;

/// <summary>How long the shop repairs something for free (rule 7.11).</summary>
internal static class Warranty
{
    /// <returns>The last day, or null if the sale had no warranty or the customer does not have the goods yet.</returns>
    public static DateOnly? EndOf(BusinessCalendar calendar, DateTimeOffset? handedOverAt, int months) => months > 0 && handedOverAt is { } at ? calendar.DayOf(at).AddMonths(months) : null;
}
