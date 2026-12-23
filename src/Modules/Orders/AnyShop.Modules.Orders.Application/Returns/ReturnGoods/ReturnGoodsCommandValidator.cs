using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Returns.ReturnGoods;

internal sealed class ReturnGoodsCommandValidator : IValidator<ReturnGoodsCommand>
{
    public void Validate(ReturnGoodsCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        ReturnLineInput.Validate(command.Lines, "lines", checks);
    }
}
