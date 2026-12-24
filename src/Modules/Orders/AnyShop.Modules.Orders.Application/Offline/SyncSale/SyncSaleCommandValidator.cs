using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.CounterSales;

namespace AnyShop.Modules.Orders.Application.Offline.SyncSale;

/// <summary>Only what cannot be a sale at all is refused. Everything else is saved, and a person looks at it.</summary>
internal sealed class SyncSaleCommandValidator(Currency currency) : IValidator<SyncSaleCommand>
{
    public void Validate(SyncSaleCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        checks.Text(command.Number, "number", "The number", 20);
        checks.That(command.SoldAt is not null, "soldAt", "The time of the sale is required.");
        checks.That(command.SoldBy is not null, "soldBy", "Say who sold it.");
        checks.That(command.PricesFrom is not null, "pricesFrom", "The age of the price list is required.");
        checks.That(command.PricesIncludeTax is not null, "pricesIncludeTax", "Say whether the prices include tax.");
        currency.CheckUnitAmount(checks, command.Total, "total", "The total");
        if (command.CashReceived is not null)
        {
            currency.CheckUnitAmount(checks, command.CashReceived, "cashReceived", "The cash received");
        }

        SaleContent.Validate(command.Lines?.ConvertAll(l => new SaleLine(l.VariantId, l.Quantity, l.Serial, l.Discount)), command.Discount, command.DiscountReason,
            currency, checks);
        foreach (var (index, line) in (command.Lines ?? []).Index())
        {
            currency.CheckUnitAmount(checks, line.UnitPrice, $"lines.{index}.unitPrice", "The price");
            Percentage.Check(checks, line.TaxRate, $"lines.{index}.taxRate", "The tax");
        }
    }
}
