using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Returns;

namespace AnyShop.Modules.Orders.Application.Exchanges.ExchangeGoods;

internal sealed class ExchangeGoodsCommandValidator(Currency currency) : IValidator<ExchangeGoodsCommand>
{
    public void Validate(ExchangeGoodsCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        ReturnLineInput.Validate(command.ReturnedLines, "returnedLines", checks);
        SaleContent.Validate(command.Lines, command.Discount, command.DiscountReason, currency, checks);
        checks.That(command.ExpectedDifference is not null, "expectedDifference", "The amount shown to the customer is required.");
        TransferPart.Check(checks, command.Transfer, currency);
        CardPart.Check(checks, command.GiftCards, currency);
        if (command.CashReceived is not null)
        {
            currency.CheckUnitAmount(checks, command.CashReceived, "cashReceived", "The cash received");
        }
    }
}
