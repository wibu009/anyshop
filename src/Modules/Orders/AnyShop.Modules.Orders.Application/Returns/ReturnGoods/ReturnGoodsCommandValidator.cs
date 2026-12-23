using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Returns.ReturnGoods;

internal sealed class ReturnGoodsCommandValidator : IValidator<ReturnGoodsCommand>
{
    public void Validate(ReturnGoodsCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        var lineIds = command.OrderLineIds ?? [];
        checks.That(lineIds.Count > 0, "orderLineIds", "Choose at least one product to return.");
        checks.That(lineIds.Distinct().Count() == lineIds.Count, "orderLineIds", "A product appears twice.");
    }
}
