using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Inventory.Contracts;

namespace AnyShop.Modules.Inventory.Application.Transfers.SendGoods;

internal sealed class SendGoodsCommandValidator : IValidator<SendGoodsCommand>
{
    private const int MaxLines = 200;

    public void Validate(SendGoodsCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        checks.OptionalText(command.Note, "note", "Note", 500);
        var lines = checks.Items(command.Lines, "lines");
        checks.That(lines.Count is > 0 and <= MaxLines, "lines", $"Choose 1 to {MaxLines} products.");
        if (lines.Count > MaxLines)
        {
            return;
        }

        checks.That(lines.DistinctBy(l => (l.VariantId, l.Serial is null ? null : SerialNumber.Clean(l.Serial))).Count() == lines.Count, "lines",
            "A product appears twice.");
        foreach (var (index, line) in lines.Index())
        {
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
