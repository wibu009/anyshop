using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;

internal sealed class ReceiveGoodsCommandValidator(Currency currency) : IValidator<ReceiveGoodsCommand>
{
    private const int MaxLines = 200;

    public void Validate(ReceiveGoodsCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        var lines = checks.Items(command.Lines, "lines");
        checks.That(lines.Count is > 0 and <= MaxLines, "lines", $"A receipt needs 1 to {MaxLines} lines.");
        checks.That(lines.DistinctBy(l => l.VariantId).Count() == lines.Count, "lines", "A product appears twice.");
        foreach (var (index, line) in lines.Index())
        {
            Quantity.Check(checks, line.Quantity, $"lines.{index}.quantity");
            currency.CheckUnitAmount(checks, line.UnitCost, $"lines.{index}.unitCost", "Unit cost");
        }
    }
}
