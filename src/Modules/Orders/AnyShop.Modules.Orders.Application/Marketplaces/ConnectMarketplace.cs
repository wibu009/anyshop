using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Domain.Marketplaces;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Marketplaces;

/// <summary>The first step: the key of the app. The answer is the page on which the owner agrees at the marketplace.</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely.</param>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record PrepareMarketplaceCommand(Guid Id, string? Provider, MarketplaceEnvironment? Environment, string? AppId, string? ServiceId, string? AppSecret) : ICommand<string>;

/// <summary>The page of consent once more, for example because the consent is over.</summary>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record AskForConsentCommand(Guid Id) : ICommand<string>;

/// <summary>The second step: the marketplace sent the owner back with a code.</summary>
/// <param name="ShopNumber">Shopee says it next to the code.</param>
[OwnerOnly]
[PausedInEmergency]
public sealed record OpenMarketplaceCommand(Guid Id, string? Code, string? ShopNumber) : ICommand<Guid>;

/// <param name="KeepBack">So many pieces of everything are never offered there.</param>
[Requires(Permission.ManageProducts)]
public sealed record KeepBackCommand(Guid Id, decimal? KeepBack) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"marketplace:{Id}";
}

/// <summary>Says which product a listing is.</summary>
/// <param name="VariantId">Empty if this shop does not sell it, so its stock stays as it is at the marketplace.</param>
[Requires(Permission.ManageProducts)]
public sealed record LinkListingCommand(Guid ShopId, Guid ListingId, Guid? VariantId) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"marketplace:{ShopId}";
}

/// <summary>Reads everything again now.</summary>
[Requires(Permission.ManageProducts, Permission.ManageOnlineOrders)]
public sealed record ReadAgainCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"marketplace:{Id}";
}

/// <summary>Both shops go their own way again. Orders that are here already stay.</summary>
[OwnerOnly]
[Confirmed]
public sealed record DisconnectMarketplaceCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"marketplace:{Id}";
}

/// <summary>Somebody read a notice about an order, or decides that an order which does not fit stays outside of this shop.</summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record DismissMarketplaceOrderCommand(Guid ShopId, string Number) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => MarketplaceOrders.KeyOf(ShopId, Number);
}

internal static class MarketplaceErrors
{
    public static readonly Error OrderNotFound = Error.NotFound("This order is not in the list any more.");
    public static readonly Error StillTried = Error.Conflict("still_tried", "This order is in the shop already, and the last step did not work yet. Repair what the notice says, and it goes on by itself.");
    public static readonly Error Unknown = Error.NotFound("AnyShop does not know this marketplace.");
    public static readonly Error NotConnected = Error.NotFound("This marketplace is not connected any more.");
    public static readonly Error NoKey = Error.Conflict("no_secret_key", "The server has no key for secrets yet, so it cannot keep this one. docs/OPERATIONS.md says how to set it.");
    public static readonly Error ListingNotFound = Error.NotFound("This is not sold at the marketplace any more.");
    public static readonly Error NoAnswer = Error.Conflict("marketplace_silent", "The marketplace does not answer at the moment. Try again in a few minutes.");

    public static Error Connected(string name) => Error.Conflict("marketplace_connected", $"{name} is connected already. Disconnect it first to use another shop.");

    public static Error Refused(string why) => Error.Conflict("marketplace_refused", $"The marketplace says: {why}");
}

internal sealed class PrepareMarketplaceCommandHandler(MarketplaceAccounts accounts, MarketplaceRules rules, IMarketplaceRepository marketplaces, WebLinks links, IReadDb db, ISecretBox secrets, IUnitOfWork unitOfWork, IAuditLog audit, TimeProvider clock)
    : ICommandHandler<PrepareMarketplaceCommand, string>
{
    public async Task<Result<string>> HandleAsync(PrepareMarketplaceCommand command, CancellationToken ct)
    {
        if (accounts.Find(command.Provider) is not { } marketplace)
        {
            return MarketplaceErrors.Unknown;
        }

        if (!secrets.IsReady)
        {
            return MarketplaceErrors.NoKey;
        }

        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        checks.That(command.Environment is { } e && rules.Environments.Contains(e), "environment", "Choose the test system or the real one.");
        var appId = checks.Text(command.AppId, "appId", "The number of the app", 50);
        var secret = checks.Text(command.AppSecret, "appSecret", "The key of the app", 200);
        var serviceId = marketplace.Info.ServiceHelp is null ? null : checks.Text(command.ServiceId, "serviceId", "The number of the service", 50);
        // They become a part of requests, so they must not contain a new line or anything else that is not printed.
        checks.That(IsPlain(appId), "appId", "This has letters that no number has. Copy it again.");
        checks.That(IsPlain(secret), "appSecret", "The key has letters that no key has. Copy it again.");
        checks.That(serviceId is null || IsPlain(serviceId), "serviceId", "This has letters that no number has. Copy it again.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var app = new MarketplaceApp(command.Environment!.Value, appId, serviceId, secret);
        return await unitOfWork.InTransactionAsync<string>("marketplaces", async () =>
        {
            if (await db.Query<MarketplaceShop>().FirstOrDefaultAsync(s => s.Id == command.Id || (s.Provider == marketplace.Info.Key && s.RemovedAt == null), ct) is { } existing)
            {
                if (existing.Tokens is not null || existing.RemovedAt is not null)
                {
                    return MarketplaceErrors.Connected(marketplace.Info.Name);
                }

                if (existing.Id == command.Id)
                {
                    // The answer got lost. The page of consent is the same, unless something else was entered now.
                    return accounts.OpenApp(existing) == app ? PageOf(app) : RequestFingerprint.Reused;
                }

                // The owner never came back from the page of the marketplace, for example because the key was wrong.
                (await marketplaces.LockAsync(existing.Id, ct))?.Remove(clock.GetUtcNow());
                await unitOfWork.SaveChangesAsync(ct);
            }

            marketplaces.Add(MarketplaceShop.Prepare(command.Id, marketplace.Info.Key, marketplace.Info.Name, command.Environment!.Value.ToString(), appId, serviceId, accounts.Close(command.Id, secret), clock.GetUtcNow()));
            audit.Record(new AuditEvent("marketplace.prepared", "Marketplace", command.Id.ToString(), $"Entered the key of an app for the marketplace \"{marketplace.Info.Name}\" ({command.Environment})"));
            return PageOf(app);
        }, ct);

        string PageOf(MarketplaceApp app) => marketplace.GetConsentPage(app, links.Marketplace(command.Id), command.Id.ToString()).AbsoluteUri;
    }

    private static bool IsPlain(string text) => text.All(c => c is > ' ' and <= '~');
}

internal sealed class AskForConsentCommandHandler(MarketplaceAccounts accounts, WebLinks links, IReadDb db) : ICommandHandler<AskForConsentCommand, string>
{
    public async Task<Result<string>> HandleAsync(AskForConsentCommand command, CancellationToken ct) =>
        await db.Query<MarketplaceShop>().SingleOrDefaultAsync(s => s.Id == command.Id && s.RemovedAt == null, ct) is { } shop && accounts.Find(shop.Provider) is { } marketplace && accounts.OpenApp(shop) is { } app
            ? marketplace.GetConsentPage(app, links.Marketplace(shop.Id), shop.Id.ToString()).AbsoluteUri : MarketplaceErrors.NotConnected;
}

internal sealed class OpenMarketplaceCommandHandler(MarketplaceAccounts accounts, IMarketplaceRepository marketplaces, IReadDb db, IOutbox outbox, IUnitOfWork unitOfWork, IAuditLog audit, TimeProvider clock) : ICommandHandler<OpenMarketplaceCommand, Guid>
{
    /// <summary>Connected again within this time, a shop goes on where it stopped (rule 5.27).</summary>
    private static readonly TimeSpan Interruption = TimeSpan.FromDays(1);

    public async Task<Result<Guid>> HandleAsync(OpenMarketplaceCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var code = checks.Text(command.Code, "code", "The code of the marketplace", 1000);
        var number = checks.OptionalText(command.ShopNumber, "shopNumber", "The number of the shop", 50);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await db.Query<MarketplaceShop>().SingleOrDefaultAsync(s => s.Id == command.Id && s.RemovedAt == null, ct) is not { } known || accounts.Find(known.Provider) is not { } marketplace || accounts.OpenApp(known) is not { } app)
        {
            return MarketplaceErrors.NotConnected;
        }

        if (!known.NeedsConsent)
        {
            // Somebody loaded the page again, and a code works only once.
            return known.Id;
        }

        var opened = await marketplace.OpenAsync(app, code, number, ct);
        if (opened.Value is not { } grant)
        {
            return opened.Refusal is { } why ? MarketplaceErrors.Refused(why) : MarketplaceErrors.NoAnswer;
        }

        if (known.ShopNumber is not null && known.ShopNumber != grant.ShopNumber)
        {
            // Its listings and orders are of another shop.
            return Error.Conflict("other_marketplace_shop", "You agreed for another shop than before. Disconnect the marketplace first to use that one.");
        }

        return await unitOfWork.InTransactionAsync<Guid>($"marketplace:{command.Id}", async () =>
        {
            if (await marketplaces.LockAsync(command.Id, ct) is not { RemovedAt: null } shop)
            {
                return MarketplaceErrors.NotConnected;
            }

            var isNew = shop.Tokens is null;
            shop.Open(grant.ShopName, grant.ShopNumber, accounts.Close(shop.Id, grant.Tokens), grant.Tokens.EndAt);
            // Somebody may have changed the stock there in the meantime.
            shop.AskForListings();
            if (isNew)
            {
                if (await marketplaces.FindRemovedAsync(shop, ct) is { } before)
                {
                    // What people said about its goods still counts. Its orders go on too, if nobody had the time to handle them by hand.
                    var isSoon = before.RemovedAt > clock.GetUtcNow() - Interruption;
                    await marketplaces.MoveAsync(before.Id, shop.Id, alsoOrders: isSoon, ct);
                    if (isSoon)
                    {
                        shop.GoOn(before);
                    }
                }

                outbox.Add(MarketplaceWork.Sync, shop.Id);
            }
            else
            {
                await outbox.WakeAsync(MarketplaceWork.Sync, shop.Id, ct);
            }

            audit.Record(new AuditEvent("marketplace.connected", "Marketplace", shop.Id.ToString(), $"Connected the shop \"{shop.Name}\" at the marketplace \"{marketplace.Info.Name}\""));
            return shop.Id;
        }, ct);
    }
}

internal sealed class KeepBackCommandHandler(IMarketplaceRepository marketplaces, IOutbox outbox, IAuditLog audit) : ICommandHandler<KeepBackCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(KeepBackCommand command, CancellationToken ct)
    {
        if (command.KeepBack is not (>= 0 and <= 1000) || !Quantity.IsWhole(command.KeepBack.Value))
        {
            return Error.InvalidField("keepBack", "Enter 0 to 1000 pieces.");
        }

        if (await marketplaces.LockAsync(command.Id, ct) is not { RemovedAt: null } shop)
        {
            return MarketplaceErrors.NotConnected;
        }

        var before = shop.KeepBack;
        shop.Keep(command.KeepBack.Value);
        await outbox.WakeAsync(MarketplaceWork.Sync, shop.Id, ct);
        audit.Record(new AuditEvent("marketplace.changed", "Marketplace", shop.Id.ToString(), $"Changed how many pieces are kept back from \"{shop.Name}\"") { Before = new { KeepBack = before }, After = new { shop.KeepBack } });
        return shop.Id;
    }
}

internal sealed class LinkListingCommandHandler(IMarketplaceRepository marketplaces, ICatalog catalog, IOutbox outbox, IAuditLog audit) : ICommandHandler<LinkListingCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(LinkListingCommand command, CancellationToken ct)
    {
        if (await marketplaces.LockAsync(command.ShopId, ct) is not { RemovedAt: null } shop)
        {
            return MarketplaceErrors.NotConnected;
        }

        if (await marketplaces.FindListingAsync(command.ListingId, ct) is not { } listing || listing.ShopId != shop.Id)
        {
            return MarketplaceErrors.ListingNotFound;
        }

        if (command.VariantId is { } id)
        {
            var found = await catalog.GetVariantsAsync([id], ct);
            if (!found.IsSuccess)
            {
                return found.Error;
            }

            if (found.Value[id].IsIngredient)
            {
                return CounterSales.SaleErrors.IsIngredient(found.Value[id]);
            }
        }

        var before = listing.VariantId;
        listing.Choose(command.VariantId);
        await outbox.WakeAsync(MarketplaceWork.Sync, shop.Id, ct);
        audit.Record(new AuditEvent("marketplace.linked", "MarketplaceListing", listing.Id.ToString(), $"Said which product \"{listing.Title}\" at \"{shop.Name}\" is") { Before = new { VariantId = before }, After = new { command.VariantId } });
        return listing.Id;
    }
}

internal sealed class ReadAgainCommandHandler(IMarketplaceRepository marketplaces, IOutbox outbox) : ICommandHandler<ReadAgainCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ReadAgainCommand command, CancellationToken ct)
    {
        if (await marketplaces.LockAsync(command.Id, ct) is not { RemovedAt: null } shop)
        {
            return MarketplaceErrors.NotConnected;
        }

        shop.AskForListings();
        await outbox.WakeAsync(MarketplaceWork.Sync, shop.Id, ct);
        return shop.Id;
    }
}

internal sealed class DisconnectMarketplaceCommandHandler(IMarketplaceRepository marketplaces, IAuditLog audit, TimeProvider clock) : ICommandHandler<DisconnectMarketplaceCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DisconnectMarketplaceCommand command, CancellationToken ct)
    {
        if (await marketplaces.LockAsync(command.Id, ct) is { RemovedAt: null } shop)
        {
            shop.Remove(clock.GetUtcNow());
            audit.Record(new AuditEvent("marketplace.removed", "Marketplace", shop.Id.ToString(), $"Disconnected the marketplace \"{shop.Name}\""));
        }

        return command.Id;
    }
}

internal sealed class DismissMarketplaceOrderCommandHandler(IMarketplaceRepository marketplaces, IAuditLog audit) : ICommandHandler<DismissMarketplaceOrderCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DismissMarketplaceOrderCommand command, CancellationToken ct)
    {
        if (await marketplaces.FindOrderAsync(command.ShopId, command.Number, ct) is not { } order)
        {
            return MarketplaceErrors.OrderNotFound;
        }

        if (order.Status == MarketplaceOrderStatus.Waiting)
        {
            order.Close();
            audit.Record(new AuditEvent("marketplace.left_out", "MarketplaceOrder", order.Id.ToString(), $"Left the order {order.Number} of a marketplace out of this shop"));
        }
        else if (order.IsStuck)
        {
            return MarketplaceErrors.StillTried;
        }

        order.Notice(null);
        return order.Id;
    }
}
