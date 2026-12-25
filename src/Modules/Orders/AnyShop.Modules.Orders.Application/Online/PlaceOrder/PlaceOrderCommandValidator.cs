using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.Rules;

namespace AnyShop.Modules.Orders.Application.Online.PlaceOrder;

internal sealed class PlaceOrderCommandValidator : IValidator<PlaceOrderCommand>
{
    public void Validate(PlaceOrderCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        CartLine.Validate(command.Lines, checks);
        checks.That(command.Delivery is not null, "delivery", "Choose how you want to get the order.");
        checks.That(command.Payment is not null, "payment", "Choose how you want to pay.");
        checks.That(command.ExpectedTotal is not null, "expectedTotal", "The total shown to the customer is required.");
        CouponAsk.Check(checks, command.Code);
        checks.That(TrackingToken.IsValid(command.TrackingToken), "trackingToken", "The secret for the link needs 32 random bytes.");
        (command.Contact ?? new ContactInput(null, null, null, null, null)).Read(command.Delivery, checks);
    }
}
