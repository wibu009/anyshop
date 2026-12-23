using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Application.Products.ChangePrice;

internal sealed class ChangePriceCommandValidator(Currency currency) : IValidator<ChangePriceCommand>
{
    public void Validate(ChangePriceCommand command, InputChecks checks) =>
        currency.CheckUnitAmount(checks, command.Price, "price", "Price");
}
