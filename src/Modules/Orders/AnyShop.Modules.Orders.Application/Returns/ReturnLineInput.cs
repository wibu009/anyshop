using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Returns;

namespace AnyShop.Modules.Orders.Application.Returns;

/// <summary>Part of an order line that comes back. One line can come back in two conditions.</summary>
public sealed record ReturnLineInput(Guid OrderLineId, decimal? Quantity, ReturnCondition? Condition)
{
    internal static void Validate(IReadOnlyList<ReturnLineInput>? input, string field, InputChecks checks, bool canBeLost = false)
    {
        var lines = checks.Items(input, field);
        checks.That(lines.Count is > 0 and <= 400, field, "Choose at least one product to return.");
        checks.That(lines.DistinctBy(l => (l.OrderLineId, l.Condition)).Count() == lines.Count, field, "A product appears twice.");
        foreach (var (index, line) in lines.Index())
        {
            AnyShop.Common.Domain.Quantity.Check(checks, line.Quantity, $"{field}.{index}.quantity");
            checks.That(line.Condition is { } condition && Enum.IsDefined(condition) && (canBeLost || condition != ReturnCondition.Lost), $"{field}.{index}.condition",
                "Choose whether the goods can be sold again or are damaged.");
        }
    }

    /// <summary>In a fixed order, for the fingerprint and for the calculation.</summary>
    internal static IReadOnlyList<ReturnedItem> ToItems(IEnumerable<ReturnLineInput> lines) =>
        [.. lines.OrderBy(l => l.OrderLineId).ThenBy(l => l.Condition).Select(l => new ReturnedItem(l.OrderLineId, l.Quantity!.Value, l.Condition!.Value))];
}
