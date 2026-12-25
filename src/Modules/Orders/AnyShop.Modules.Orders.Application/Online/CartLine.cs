using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Online;

/// <param name="Extras">What the customer chose, for example <c>topping/pearls</c>.</param>
/// <param name="Note">What the customer asks for.</param>
public sealed record CartLine(Guid VariantId, decimal? Quantity, IReadOnlyList<string>? Extras = null, string? Note = null)
{
    private const int MaxLines = 50;

    internal Extras Choice => new(Extras, Note);

    /// <summary>In a fixed order, for the fingerprint of the request.</summary>
    internal static IEnumerable<CartLine> Sort(IEnumerable<CartLine> lines) => lines.OrderBy(l => l.VariantId).ThenBy(l => l.Choice.Key, StringComparer.Ordinal)
        .Select(l => l with { Extras = l.Choice.Clean().Ids, Note = l.Choice.Clean().Note });

    internal static void Validate(IReadOnlyList<CartLine>? input, InputChecks checks)
    {
        var lines = checks.Items(input, "lines");
        checks.That(lines.Count is > 0 and <= MaxLines, "lines", $"An order needs 1 to {MaxLines} products.");
        if (lines.Count > MaxLines)
        {
            return;
        }

        checks.That(lines.DistinctBy(l => (l.VariantId, l.Choice.Key)).Count() == lines.Count, "lines", "A product appears twice. Change its quantity instead.");
        foreach (var (index, line) in lines.Index())
        {
            AnyShop.Common.Domain.Quantity.Check(checks, line.Quantity, $"lines.{index}.quantity");
            line.Choice.Validate(checks, $"lines.{index}");
        }
    }
}
