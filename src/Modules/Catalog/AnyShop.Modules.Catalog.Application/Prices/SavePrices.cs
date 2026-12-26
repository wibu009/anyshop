using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Prices;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Prices;

/// <summary>Replaces all special prices of a product (rule 2.18). Later sales use them, and past ones stay as they are.</summary>
[Requires(Permission.ManageProducts)]
[PausedInEmergency(ExceptOwner = true)]
public sealed record SavePricesCommand(Guid ProductId, List<PriceInput>? Prices) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"prices:{ProductId}";
}

/// <param name="LocationId">The price at a location. Then there is neither a group nor a quantity.</param>
/// <param name="GroupId">Empty for everybody.</param>
/// <param name="From">Empty or 0 for any quantity.</param>
public sealed record PriceInput(Guid VariantId, Guid? LocationId, Guid? GroupId, decimal? From, decimal? Price);

internal sealed class SavePricesCommandHandler(ISpecialPriceRepository prices, IProductRepository products, IReadDb db, IPriceGroups groups, IPriceLocations locations, IAuditLog audit, IUnitOfWork unitOfWork, Currency currency) : ICommandHandler<SavePricesCommand, Guid>
{
    /// <summary>A shirt in 20 variants with 5 steps for 5 groups.</summary>
    private const int Most = 500;

    public async Task<Result<Guid>> HandleAsync(SavePricesCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var asked = checks.Items(command.Prices, "prices");
        checks.That(command.Prices is not null && asked.Count <= Most, "prices", $"A product can have at most {Most} special prices.");
        foreach (var (index, line) in asked.Take(Most).Index())
        {
            var field = $"prices.{index}";
            currency.CheckUnitAmount(checks, line.Price, $"{field}.price", "Price");
            if (line.From is not (null or 0))
            {
                Quantity.Check(checks, line.From, $"{field}.from");
            }

            checks.That(line.LocationId is null ? line.GroupId is not null || line.From > 0 : line.GroupId is null && line.From is null or 0, $"{field}.from",
                "A price is for a location, or for a group, a quantity or both.");
        }

        checks.That(asked.DistinctBy(l => (l.VariantId, l.LocationId, l.GroupId, From: l.From ?? 0)).Count() == asked.Count, "prices", "Two prices are for the same case. Remove one of them.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var ids = await db.Query<Variant>().Where(v => v.ProductId == command.ProductId).Select(v => v.Id).ToListAsync(ct);
        if (ids.Count == 0)
        {
            return ProductErrors.ProductNotFound;
        }

        // Nobody removes a group while its prices are saved.
        await unitOfWork.LockAsync(IPriceGroups.LockKey, ct);
        // The new rows lock their variants in the order of the request. Sales lock them in a fixed one, so without this both could wait for each other.
        var variants = (await products.LockVariantsAsync(ids, ct)).ToDictionary(v => v.Id);
        if (!asked.All(l => variants.ContainsKey(l.VariantId)))
        {
            return ProductErrors.VariantInRequestNotFound;
        }

        var product = variants[ids[0]].Product;
        if (product.Type.Unit == UnitOfMeasure.Piece && asked.Any(l => !Quantity.IsWhole(l.From ?? 0)))
        {
            return Error.InvalidField("prices", "This is counted by pieces, so the quantity is a whole number, without dots or commas.");
        }

        if (product.Type.Unit == UnitOfMeasure.Piece && asked.Any(l => l is { LocationId: null, GroupId: null, From: < 2 }))
        {
            return Error.InvalidField("prices", "A price for everybody starts at two pieces. For one piece, change the normal price.");
        }

        if (!await groups.ExistAsync([.. asked.Select(l => l.GroupId).OfType<Guid>().Distinct()], ct) || !await locations.ExistAsync([.. asked.Select(l => l.LocationId).OfType<Guid>().Distinct()], ct))
        {
            return Error.InvalidField("prices", "A group or a location does not exist any more. Reload the page.");
        }

        var old = await prices.GetAsync(ids, ct);
        prices.Replace(old, asked.Select(l => SpecialPrice.Create(l.VariantId, l.LocationId, l.GroupId, l.From ?? 0, l.Price!.Value)));
        audit.Record(new AuditEvent("prices.changed", "Product", command.ProductId.ToString(), $"Changed the special prices of \"{product.Name}\"")
        {
            Before = old.Select(p => new { variants[p.VariantId].Sku, p.LocationId, p.GroupId, p.FromQuantity, p.Price }), After = asked.Select(p => new { variants[p.VariantId].Sku, p.LocationId, p.GroupId, FromQuantity = p.From ?? 0, p.Price }),
        });
        return command.ProductId;
    }
}
