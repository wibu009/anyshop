using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Online.TakeOrder;

internal sealed class TakeOrderCommandValidator(Currency currency) : IValidator<TakeOrderCommand>
{
    public void Validate(TakeOrderCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        CartLine.Validate(command.Lines, checks);
        checks.That(command.Delivery is not null, "delivery", "Choose how the customer gets the order.");
        checks.That(command.Payment is not null, "payment", "Choose how the customer pays.");
        checks.That(command.Source is not null and not (OrderSource.Web or OrderSource.Shopee or OrderSource.TikTokShop) && Enum.IsDefined(command.Source.Value), "source", "Choose where the order came from.");
        checks.That(command.ExpectedTotal is not null, "expectedTotal", "The total shown to the customer is required.");
        currency.CheckUnitAmount(checks, command.Deposit ?? 0, "deposit", "The deposit");
        CouponAsk.Check(checks, command.Code);
        checks.That(TrackingToken.IsValid(command.TrackingToken), "trackingToken", "The secret for the link needs 32 random bytes.");
        Discount.Check(checks, command.Discount, "discount", currency);
        checks.OptionalText(command.DiscountReason, "discountReason", "The reason", 200);
        (command.Contact ?? new ContactInput(null, null, null, null, null)).Read(command.Delivery, checks);
    }
}
