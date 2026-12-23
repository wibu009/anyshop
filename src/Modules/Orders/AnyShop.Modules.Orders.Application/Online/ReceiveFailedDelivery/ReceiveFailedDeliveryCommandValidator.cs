using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.Returns;

namespace AnyShop.Modules.Orders.Application.Online.ReceiveFailedDelivery;

internal sealed class ReceiveFailedDeliveryCommandValidator : IValidator<ReceiveFailedDeliveryCommand>
{
    public void Validate(ReceiveFailedDeliveryCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        ReturnLineInput.Validate(command.Lines, "lines", checks, canBeLost: true);
    }
}
