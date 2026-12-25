using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Application.Tabs;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;
using AnyShop.Modules.Orders.Domain.Tables;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Tables;

/// <summary>What guests asked for and nobody has answered, the oldest first (rule 5.24).</summary>
[Requires(Permission.Sell)]
public sealed record GetWaitingGuestsQuery(Guid LocationId) : IQuery<IReadOnlyList<WaitingGuestsResponse>>;

/// <param name="Rules">What refuses it now, and what somebody has to confirm first, such as the age.</param>
public sealed record WaitingGuestsResponse(Guid Id, string Table, DateTimeOffset SentAt, IReadOnlyList<WaitingLineResponse> Lines, IReadOnlyList<RuleResponse> Rules);

public sealed record WaitingLineResponse(string ProductName, string Options, string? Note, decimal UnitPrice, decimal Quantity);

internal sealed class GetWaitingGuestsQueryHandler(IReadDb db, IInventory inventory, ICatalog catalog, ShopRules rules) : IQueryHandler<GetWaitingGuestsQuery, IReadOnlyList<WaitingGuestsResponse>>
{
    public async Task<Result<IReadOnlyList<WaitingGuestsResponse>>> HandleAsync(GetWaitingGuestsQuery query, CancellationToken ct)
    {
        var location = await inventory.CheckLocationAsync(query.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var waiting = await db.Query<GuestRequest>().Where(r => r.LocationId == query.LocationId && r.Status == GuestRequestStatus.Waiting).OrderBy(r => r.CreatedAt).ToListAsync(ct);
        if (waiting.Count == 0)
        {
            return Result.From<IReadOnlyList<WaitingGuestsResponse>>([]);
        }

        var variants = await catalog.GetVariantsAsync([.. waiting.SelectMany(r => r.Lines).Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var answers = new List<WaitingGuestsResponse>();
        foreach (var request in waiting)
        {
            var (_, outcome) = await rules.ApplyAsync([.. request.Lines.Select(l => l.ToItem())], variants.Value, RulePlace.Counter, coupon: null, ct);
            answers.Add(new WaitingGuestsResponse(request.Id, request.TableName, request.CreatedAt,
                [.. request.Lines.Select(l => new WaitingLineResponse(l.ProductName, l.Options, l.Note, l.UnitPrice, l.Quantity))],
                // Discounts come when the guests pay.
                [.. RuleResponse.From(outcome).Where(r => r.Do is nameof(RuleAction.Refuse) or nameof(RuleAction.Confirm) or nameof(RuleAction.Remind))]));
        }

        return answers;
    }
}

/// <summary>Writes what the guests asked for on the tab of their table. Safe to repeat.</summary>
[Requires(Permission.Sell)]
public sealed record AcceptGuestsCommand(Guid Id, List<ConfirmedRule>? ConfirmedRules) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"guest-request:{Id}";
}

internal sealed class AcceptGuestsCommandHandler(ITableRepository tables, TableDesk desk, TabDesk tabs, IInventory inventory, ICatalog catalog, IAvailability availability, ShopRules rules, ICurrentAccess access, ICurrentActor actor, TimeProvider clock)
    : ICommandHandler<AcceptGuestsCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(AcceptGuestsCommand command, CancellationToken ct)
    {
        if (await tables.LockRequestAsync(command.Id, ct) is not { } request || !access.Get().CanUse(request.LocationId))
        {
            return TableErrors.RequestNotFound;
        }

        var accepted = request.Accept();
        if (!accepted.IsSuccess)
        {
            return accepted.Error;
        }

        if (!accepted.Value)
        {
            return command.Id;
        }

        var location = await inventory.CheckLocationAsync(request.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        if (!await desk.IsOnAsync(ct))
        {
            return TableErrors.Off;
        }

        var variants = await catalog.GetVariantsAsync([.. request.Lines.Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        if (request.Lines.Select(l => variants.Value[l.VariantId]).FirstOrDefault(v => v.IsArchived || v.IsIngredient || v.HasSerials) is { } gone)
        {
            return TableErrors.NotSold(gone.Label);
        }

        if (request.Lines.Select(l => variants.Value[l.VariantId]).FirstOrDefault(v => v is { IsBundle: true, Recipe.Count: 0 }) is { } empty)
        {
            return ExtraErrors.NoParts(empty.Label);
        }

        // The tab remembers what is in a bundle now, because the guests get exactly that.
        IReadOnlyList<PricedItem> items = [.. request.Lines.Select(l => variants.Value[l.VariantId] is { IsBundle: true } box ? Extras.MadeOf(l.ToItem(), box, []) : l.ToItem())];
        if (await TabDates.CheckAsync(availability, items, variants.Value, request.LocationId, ct) is { } expired)
        {
            return expired;
        }

        var (_, outcome) = await rules.ApplyAsync(items, variants.Value, RulePlace.Counter, coupon: null, ct);
        var allowed = ShopRules.Check(outcome, command.ConfirmedRules);
        if (!allowed.IsSuccess)
        {
            return allowed.Error;
        }

        var tab = await tabs.OpenByNameAsync(request.LocationId, request.TableName, ct);
        if (!tab.IsSuccess)
        {
            return tab.Error;
        }

        var added = tab.Value.Add(
            // Not the ID that the phone chose: something else could have it already.
            TabRound.Create(Guid.CreateVersion7(), actor.Get(), request.Fingerprint, clock.GetUtcNow()),
            [.. items.Select(TabLine.Create)]);
        return added.IsSuccess ? command.Id : added.Error;
    }
}

/// <summary>Tells the guests that it does not work. Safe to repeat.</summary>
/// <param name="Reason">The guests read it.</param>
[Requires(Permission.Sell)]
public sealed record RefuseGuestsCommand(Guid Id, string? Reason) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"guest-request:{Id}";
}

internal sealed class RefuseGuestsCommandHandler(ITableRepository tables, ICurrentAccess access) : ICommandHandler<RefuseGuestsCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RefuseGuestsCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var reason = checks.Text(command.Reason, "reason", "The reason", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await tables.LockRequestAsync(command.Id, ct) is not { } request || !access.Get().CanUse(request.LocationId))
        {
            return TableErrors.RequestNotFound;
        }

        var refused = request.Refuse(reason);
        return refused.IsSuccess ? command.Id : refused.Error;
    }
}
