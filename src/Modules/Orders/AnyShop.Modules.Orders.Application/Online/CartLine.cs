using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Online;

public sealed record CartLine(Guid VariantId, decimal? Quantity)
{
    private const int MaxLines = 50;

    internal static void Validate(IReadOnlyList<CartLine>? input, InputChecks checks)
    {
        var lines = checks.Items(input, "lines");
        checks.That(lines.Count is > 0 and <= MaxLines, "lines", $"An order needs 1 to {MaxLines} products.");
        if (lines.Count > MaxLines)
        {
            return;
        }

        checks.That(lines.DistinctBy(l => l.VariantId).Count() == lines.Count, "lines", "A product appears twice. Change its quantity instead.");
        foreach (var (index, line) in lines.Index())
        {
            AnyShop.Common.Domain.Quantity.Check(checks, line.Quantity, $"lines.{index}.quantity");
        }
    }
}
