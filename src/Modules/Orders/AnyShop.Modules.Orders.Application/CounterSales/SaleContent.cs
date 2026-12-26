using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Common.Domain;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.CounterSales;

/// <summary>What a customer buys. A quote, a sale and an exchange share it, so all calculate the same total.</summary>
/// <param name="Discount">On the whole sale, after the discounts of the lines.</param>
internal sealed record SaleContent(IReadOnlyList<SaleLine> Lines, Discount? Discount, string? DiscountReason)
{
    /// <summary>The rules of the shop that the cashier confirmed. Not a part of what is sold, so not of the fingerprint.</summary>
    public IReadOnlyCollection<ConfirmedRule>? ConfirmedRules { get; init; }

    /// <summary>A code that makes the sale cheaper.</summary>
    public string? Code { get; init; }

    /// <summary>Who buys it, if the shop knows.</summary>
    public Guid? CustomerId { get; init; }

    /// <summary>A table orders it. It pays what is on the shelf, because nobody knows yet how much it orders in the end, or who pays.</summary>
    public bool IsForTable { get; init; }

    /// <summary>For an exchange: the order whose customer gets the same prices again.</summary>
    public Order? Exchanged { get; init; }

    /// <summary>How many points this customer uses.</summary>
    public long Points { get; init; }

    private const int MaxLines = 200;

    public static SaleContent Create(IEnumerable<SaleLine> lines, Discount? discount, string? discountReason) =>
        new([.. lines.Select(l => l.Clean())], discount, string.IsNullOrWhiteSpace(discountReason) ? null : discountReason.Trim());

    /// <summary>Also the parts that a table got, because the bundle can have others by now.</summary>
    public IReadOnlyCollection<Guid> VariantIds => [.. Lines.Select(l => l.VariantId).Concat(Lines.SelectMany(l => l.Ordered?.Parts ?? []).Select(p => p.VariantId)).Distinct()];

    public bool HasDiscount => Discount is not null || Lines.Any(l => l.Discount is not null);

    /// <summary>In a fixed order for the fingerprint of the request.</summary>
    public IEnumerable<SaleLine> SortedLines => Lines.OrderBy(l => l.VariantId).ThenBy(l => l.Serial, StringComparer.Ordinal).ThenBy(l => l.Choice.Key, StringComparer.Ordinal).ThenBy(l => l.TabLineId)
        .ThenBy(l => l.Quantity).ThenBy(l => l.Discount?.Percent).ThenBy(l => l.Discount?.Amount);

    /// <summary>Far away from the limits of a number. How many the customer has is another question.</summary>
    public static void CheckPoints(InputChecks checks, long? points) => checks.That(points is null or (>= 0 and <= 1_000_000_000), "points", "This is not a number of points.");

    public static void Validate(
        IReadOnlyList<SaleLine>? saleLines, Discount? discount, string? discountReason, Currency currency, InputChecks checks)
    {
        Discount.Check(checks, discount, "discount", currency);
        checks.OptionalText(discountReason, "discountReason", "The reason", 200);
        var lines = checks.Items(saleLines, "lines");
        checks.That(lines.Count is > 0 and <= MaxLines, "lines", $"A sale needs 1 to {MaxLines} products.");
        if (lines.Count > MaxLines)
        {
            return;
        }

        // The same product can be in several lines: two guests order the same tea. A piece can only be sold once.
        var pieces = lines.Where(l => l.Serial is not null).Select(l => (l.VariantId, l.Clean().Serial)).ToList();
        checks.That(pieces.Distinct().Count() == pieces.Count, "lines", "A serial number appears twice.");
        var ordered = lines.Select(l => l.TabLineId).OfType<Guid>().ToList();
        checks.That(ordered.Distinct().Count() == ordered.Count && lines.All(l => l.TabLineId is null || l.Serial is null), "lines", "A line of the tab appears twice.");
        foreach (var (index, line) in lines.Index())
        {
            Discount.Check(checks, line.Discount, $"lines.{index}.discount", currency);
            line.Choice.Validate(checks, $"lines.{index}");
            if (line.Serial is null)
            {
                Quantity.Check(checks, line.Quantity, $"lines.{index}.quantity");
            }
            else
            {
                checks.That(SerialNumber.IsValid(line.Serial), $"lines.{index}.serial", "This is not a serial number.");
                checks.That(line.Quantity is null or 1, $"lines.{index}.quantity", "A serial number is one piece.");
            }
        }
    }
}
