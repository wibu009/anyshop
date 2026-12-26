using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.Rules;

namespace AnyShop.Modules.Orders.Application.CounterSales.SellAtCounter;

internal sealed class SellAtCounterCommandValidator(Currency currency) : IValidator<SellAtCounterCommand>
{
    public void Validate(SellAtCounterCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        SaleContent.Validate(command.Lines, command.Discount, command.DiscountReason, currency, checks);
        checks.That(command.ExpectedTotal is not null, "expectedTotal", "The total shown to the customer is required.");
        checks.That(command.Lines?.TrueForAll(l => l is null || l.TabLineId is not null == command.TabId is not null) != false, "tabId", "A sale for a table takes what is on its tab, and nothing else.");
        checks.That(command.RepairId is null || command.TabId is null, "repairId", "A sale pays for a repair or for a table, not for both.");
        CouponAsk.Check(checks, command.Code);
        SaleContent.CheckPoints(checks, command.Points);
        TransferPart.Check(checks, command.Transfer, currency);
        CardPart.Check(checks, command.GiftCards, currency);
        if (command.PaidLater is not null)
        {
            currency.CheckUnitAmount(checks, command.PaidLater, "paidLater", "The amount to pay later");
            checks.That(command.PaidLater <= command.ExpectedTotal, "paidLater", "Nobody can pay more than the total later.");
            checks.That(command.PaidLater == 0 || command.CustomerId is not null, "customerId", "Choose who pays later.");
        }

        if (command.CashReceived is not null)
        {
            currency.CheckUnitAmount(checks, command.CashReceived, "cashReceived", "The cash received");
        }
    }
}
