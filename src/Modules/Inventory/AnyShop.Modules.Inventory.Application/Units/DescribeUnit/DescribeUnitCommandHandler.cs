using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Units.DescribeUnit;

internal sealed class DescribeUnitCommandHandler(
    IReadDb db, IStockRepository stock, ICatalog catalog, IAuditLog audit, Currency currency)
    : ICommandHandler<DescribeUnitCommand, UnitResponse>
{
    public async Task<Result<UnitResponse>> HandleAsync(DescribeUnitCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var note = checks.OptionalText(command.Note, "note", "Note", 500);
        if (command.Price is not null)
        {
            currency.CheckUnitAmount(checks, command.Price, "price", "Price");
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        if (await db.Query<StockUnit>().Where(u => u.Id == command.Id).Select(u => (Guid?)u.VariantId).SingleOrDefaultAsync(ct) is not { } variantId)
        {
            return Error.NotFound("This piece does not exist.");
        }

        // A sale reads the price while it holds this lock, so the price cannot change under it.
        await catalog.LockVariantsAsync([variantId], ct);
        var unit = (await stock.GetUnitsAsync([command.Id], ct)).Single();
        if (unit.Price != command.Price)
        {
            audit.Record(new AuditEvent("price.changed", "Stock unit", unit.Id.ToString(), $"Changed the price of the piece {unit.Serial}")
            {
                Before = new { unit.Price }, After = new { command.Price },
            });
        }

        unit.Describe(command.Price, note);
        return new UnitResponse(unit.Id, unit.VariantId, unit.Serial, unit.LocationId, unit.Status.ToString(), unit.UnitCost, unit.Price, unit.Note);
    }
}
