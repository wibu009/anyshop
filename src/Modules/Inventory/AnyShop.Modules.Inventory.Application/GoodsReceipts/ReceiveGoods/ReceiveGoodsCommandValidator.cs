using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Inventory.Contracts;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;

internal sealed class ReceiveGoodsCommandValidator(Currency currency) : IValidator<ReceiveGoodsCommand>
{
    private const int MaxLines = 200;
    private const int MaxSerials = 500;

    public void Validate(ReceiveGoodsCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        checks.OptionalText(command.SupplierReference, "supplierReference", "The supplier's document number", 100);
        checks.That(command.PaidFrom is null || Enum.IsDefined(command.PaidFrom.Value), "paidFrom", "Choose how you pay.");
        // Without one, nobody could correct the payment later.
        checks.That(command.PaidFrom is null || command.SupplierId is not null, "supplierId", "Choose the supplier that gets the money. If you have none, add one, such as “Market”.");
        var lines = checks.Items(command.Lines, "lines");
        checks.That(lines.Count is > 0 and <= MaxLines, "lines", $"A receipt needs 1 to {MaxLines} lines.");
        if (lines.Count > MaxLines)
        {
            return;
        }

        // Pieces with serial numbers may have different costs, so such a product can have several lines.
        var counted = lines.Where(l => l.Serials is null).ToList();
        checks.That(counted.DistinctBy(l => (l.VariantId, l.Batch?.Trim(), l.ExpiresOn)).Count() == counted.Count, "lines", "A product appears twice.");
        var serials = lines.Where(l => l.Serials is not null).SelectMany(l => l.Serials!.Select(s => (l.VariantId, SerialNumber.Clean(s)))).ToList();
        checks.That(serials.Count <= MaxSerials, "lines", $"A receipt can have at most {MaxSerials} serial numbers.");
        checks.That(serials.Distinct().Count() == serials.Count, "lines", "A serial number appears twice.");
        foreach (var (index, line) in lines.Index())
        {
            checks.OptionalText(line.Batch, $"lines.{index}.batch", "The batch", 50);
            checks.That(line.ExpiresOn is null or { Year: >= 2000 and <= 2200 }, $"lines.{index}.expiresOn", "This is not a date on a box.");
            if (line.TotalCost is null)
            {
                currency.CheckUnitAmount(checks, line.UnitCost, $"lines.{index}.unitCost", "Unit cost");
            }
            else
            {
                currency.CheckUnitAmount(checks, line.TotalCost, $"lines.{index}.totalCost", "The cost of all of it");
                checks.That(line.UnitCost is null && line.Serials is null, $"lines.{index}.totalCost", "Give either the cost of one piece or the cost of all of it.");
            }

            if (line is { TotalCost: { } total, Quantity: > 0 } && currency.Round(line.CostOfOne * line.Quantity.Value) != total)
            {
                // Otherwise the debt to the supplier would differ from the bill.
                checks.That(false, $"lines.{index}.totalCost", "One of so many pieces costs too little to write it down exactly. Receive a smaller quantity at a time.");
            }

            if (line.Serials is null)
            {
                Quantity.Check(checks, line.Quantity, $"lines.{index}.quantity");
                checks.That(line.Price is null, $"lines.{index}.price", "Only pieces with a serial number can have their own price.");
                continue;
            }

            checks.That(line.Serials.Count > 0 && line.Serials.All(SerialNumber.IsValid), $"lines.{index}.serials",
                "Give a serial number of at most 64 characters for every piece.");
            checks.That(line.Quantity is null || line.Quantity == line.Serials.Count, $"lines.{index}.quantity",
                "The quantity does not match the number of serial numbers.");
            if (line.Price is not null)
            {
                currency.CheckUnitAmount(checks, line.Price, $"lines.{index}.price", "Price");
            }
        }
    }
}
