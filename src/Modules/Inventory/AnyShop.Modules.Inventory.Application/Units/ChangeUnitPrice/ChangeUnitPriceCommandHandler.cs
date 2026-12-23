using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Inventory.Application.Units.ChangeUnitPrice;

internal sealed class ChangeUnitPriceCommandHandler(UnitDesk desk, IAuditLog audit, Currency currency)
    : ICommandHandler<ChangeUnitPriceCommand, UnitResponse>
{
    public async Task<Result<UnitResponse>> HandleAsync(ChangeUnitPriceCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        if (command.Price is not null)
        {
            currency.CheckUnitAmount(checks, command.Price, "price", "Price");
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        // A sale reads the price while it holds the same lock, so the price cannot change under it.
        if (await desk.LockAsync(command.Id, ct) is not { } unit)
        {
            return UnitDesk.NotFound;
        }

        if (unit.Price != command.Price)
        {
            audit.Record(new AuditEvent("price.changed", "Stock unit", unit.Id.ToString(), $"Changed the price of the piece {unit.Serial}")
            {
                Before = new { unit.Price }, After = new { command.Price },
            });
        }

        unit.ChangePrice(command.Price);
        return UnitResponse.From(unit);
    }
}
