using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.CounterSales.SellAtCounter;

internal sealed class SellAtCounterCommandValidator : IValidator<SellAtCounterCommand>
{
    public void Validate(SellAtCounterCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        SaleLines.Validate(command.Lines, checks);
        checks.That(command.ExpectedTotal is not null, "expectedTotal", "The total shown to the customer is required.");
    }
}
