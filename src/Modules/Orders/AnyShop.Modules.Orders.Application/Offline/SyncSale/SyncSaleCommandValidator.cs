using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Offline.SyncSale;

/// <summary>Only what is no sale at all is refused, because the goods are gone. Everything else is saved, and a person looks at it.</summary>
internal sealed class SyncSaleCommandValidator : IValidator<SyncSaleCommand>
{
    private const int MostLines = 1000;

    /// <summary>What the column in the database can hold.</summary>
    private const decimal MostTotal = 1_000_000_000_000_000m;

    public void Validate(SyncSaleCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        checks.Text(command.Number, "number", "The number", 100);
        checks.That(command.SoldAt is not null, "soldAt", "The time of the sale is required.");
        checks.That(command.SoldBy is not null, "soldBy", "Say who sold it.");
        checks.That(command.PricesFrom is not null, "pricesFrom", "The age of the price list is required.");
        checks.That(command.PricesIncludeTax is not null, "pricesIncludeTax", "Say whether the prices include tax.");
        checks.That(command.Total is >= 0 and <= MostTotal, "total", "The total is required.");
        var lines = checks.Items(command.Lines, "lines");
        checks.That(lines.Count is > 0 and <= MostLines, "lines", $"A sale needs 1 to {MostLines} products.");
    }
}
