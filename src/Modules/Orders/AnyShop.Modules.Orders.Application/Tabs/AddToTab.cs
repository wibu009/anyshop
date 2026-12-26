using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;
using AnyShop.Modules.Orders.Domain.Tabs;

namespace AnyShop.Modules.Orders.Application.Tabs;

/// <summary>Writes down what a table orders. The first time opens the tab (rule 5.22).</summary>
/// <param name="Id">Of this round, chosen by the client, so sending it again adds nothing.</param>
/// <param name="TabId">Also chosen by the client. An unknown one opens a tab.</param>
/// <param name="Name">For a new tab, for example "Table 4".</param>
/// <param name="ConfirmedRules">What the rules of the shop ask for, such as the age. Nobody is asked again at the payment.</param>
/// <param name="Lines">Discounts come when the guests pay.</param>
[Requires(Permission.Sell)]
public sealed record AddToTabCommand(Guid Id, Guid TabId, Guid LocationId, string? Name, List<SaleLine>? Lines, List<ConfirmedRule>? ConfirmedRules = null) : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"tab:{TabId}";
}

internal sealed class AddToTabCommandValidator(Currency currency) : IValidator<AddToTabCommand>
{
    public void Validate(AddToTabCommand command, InputChecks checks)
    {
        RequestFingerprint.CheckId(checks, command.Id);
        checks.That(command.TabId != Guid.Empty, "tabId", "The tab needs its own ID.");
        SaleContent.Validate(command.Lines, discount: null, discountReason: null, currency, checks);
        checks.That(command.Lines?.TrueForAll(l => l is null or { Discount: null, TabLineId: null }) != false, "lines", "A discount comes when the guests pay.");
    }
}

internal sealed class AddToTabCommandHandler(
    ITabRepository tabs, ICatalog catalog, IPriceList prices, IAvailability availability, IInventory inventory, ISettings settings, ShopRules rules, IUnitOfWork unitOfWork, ICurrentAccess access, ICurrentActor actor, TimeProvider clock)
    : ICommandHandler<AddToTabCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(AddToTabCommand command, CancellationToken ct)
    {
        var sale = SaleContent.Create(command.Lines!, discount: null, discountReason: null);
        var fingerprint = RequestFingerprint.Of(new { command.TabId, command.LocationId, Lines = sale.SortedLines });
        var tab = await tabs.LockAsync(command.TabId, ct);
        if (tab is not null && (!access.Get().CanUse(tab.LocationId) || tab.LocationId != command.LocationId))
        {
            return TabErrors.NotFound;
        }

        if (tab?.Rounds.SingleOrDefault(r => r.Id == command.Id) is { } sent)
        {
            return RequestFingerprint.Compare(sent.Fingerprint, fingerprint);
        }

        if (tab?.ClosedAt is not null)
        {
            return TabErrors.Closed(tab.Name);
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        if (!await settings.GetAsync(OrderSettings.UsesTabs, ct))
        {
            return TabErrors.Off;
        }

        var now = clock.GetUtcNow();
        if (tab is null)
        {
            var checks = new InputChecks();
            var name = checks.Text(command.Name, "name", "The name of the table", 40);
            if (checks.Error is { } error)
            {
                return error;
            }

            await unitOfWork.LockAsync($"tab-names:{command.LocationId}", ct);
            if (await tabs.IsNameTakenAsync(command.LocationId, name, command.TabId, ct))
            {
                return TabErrors.NameTaken(name);
            }

            tab = Tab.Open(command.TabId, command.LocationId, name, now);
            tabs.Add(tab);
        }

        var variants = await catalog.GetVariantsAsync(sale.VariantIds, ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        // What the menu says. Nobody knows yet how much the table orders in the end, or who pays.
        var shelf = await prices.GetAsync([.. sale.Lines.Select(l => new PricedQuantity(variants.Value[l.VariantId], 0))], new PricePlace(command.LocationId), ct);
        var items = new List<PricedItem>();
        foreach (var line in sale.Lines)
        {
            var variant = variants.Value[line.VariantId];
            if (variant.IsIngredient)
            {
                return SaleErrors.IsIngredient(variant);
            }

            if (variant.HasSerials || line.Serial is not null)
            {
                return TabErrors.NeedsSerial(variant.Label);
            }

            var (item, unclear) = line.Choice.AddTo(new PricedItem(variant.Id, variant.ProductName, variant.Options, variant.Sku, null, null, line.Quantity!.Value,
                shelf[variant.Id], variant.AverageCost, variant.TaxRate, null), variant);
            if (unclear is not null)
            {
                return unclear;
            }

            items.Add(item);
        }

        if (await TabDates.CheckAsync(availability, items, variants.Value, command.LocationId, ct) is { } expired)
        {
            return expired;
        }

        // What the shop does not sell now is refused now, and not when the guests want to pay.
        var (_, outcome) = await rules.ApplyAsync(items, variants.Value, RulePlace.Counter, coupon: null, ct);
        var allowed = ShopRules.Check(outcome, command.ConfirmedRules);
        if (!allowed.IsSuccess)
        {
            return allowed.Error;
        }

        var added = tab.Add(TabRound.Create(command.Id, actor.Get(), fingerprint, now), items.ConvertAll(TabLine.Create));
        return added.IsSuccess ? SaveOutcome.Created : added.Error;
    }
}
