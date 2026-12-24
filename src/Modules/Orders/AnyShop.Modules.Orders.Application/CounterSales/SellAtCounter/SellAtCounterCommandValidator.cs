using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.CounterSales.SellAtCounter;

internal sealed class SellAtCounterCommandValidator(Currency currency) : IValidator<SellAtCounterCommand>
{
    public void Validate(SellAtCounterCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        SaleContent.Validate(command.Lines, command.Discount, command.DiscountReason, currency, checks);
        checks.That(command.ExpectedTotal is not null, "expectedTotal", "The total shown to the customer is required.");
        TransferPart.Check(checks, command.Transfer, currency);
        if (command.CashReceived is not null)
        {
            currency.CheckUnitAmount(checks, command.CashReceived, "cashReceived", "The cash received");
        }
    }
}
