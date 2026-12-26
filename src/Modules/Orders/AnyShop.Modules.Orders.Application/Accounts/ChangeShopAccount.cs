using AnyShop.Modules.Orders.Domain.Online;
using System.Security.Cryptography;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Online.TrackOrder;
using AnyShop.Modules.Orders.Domain.Accounts;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Accounts;

/// <summary>Changes of the own account. All of them need no permission, only that somebody is signed in.</summary>
[Public]
public sealed record SaveShopProfileCommand(string? Name, string? Phone) : ICommand<string>;

/// <param name="Id">Chosen by the browser. The same one again changes the address.</param>
[Public]
public sealed record SaveShopAddressCommand(Guid Id, string? Name, string? Phone, string? Street, string? Ward, string? Province) : ICommand<string>;

[Public]
public sealed record RemoveShopAddressCommand(Guid Id) : ICommand<string>;

/// <summary>Remembers products, or forgets them.</summary>
[Public]
public sealed record SaveWishesCommand(List<Guid>? Add, List<Guid>? Remove) : ICommand<string>;

/// <summary>Puts an order that somebody made without signing in into the account. The link proves whose it is.</summary>
[Public]
public sealed record ClaimOrderCommand(string? Token) : ICommand<string>;

/// <summary>Opens the page of an own order. The browser makes a new secret for it, because the shop does not know the old one.</summary>
[Public]
public sealed record OpenOwnOrderCommand(string? Number, string? TrackingToken) : ICommand<string>;

/// <summary>A code that the customer shows at the counter, so somebody there can connect the account with the person.</summary>
[Public]
public sealed record MakeConnectCodeCommand : ICommand<string>;

/// <summary>The account goes away with its addresses and wishes. Orders stay with the shop (rule 10.2).</summary>
[Public]
public sealed record RemoveShopAccountCommand : ICommand<string>;

/// <summary>The customer stands at the counter and shows the code. From then on, the account shows points, purchases and prices of the person.</summary>
[Requires(Permission.ManageCustomers)]
public sealed record ConnectAccountCommand(Guid CustomerId, string? Code) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"customer:{CustomerId}";
}

[Requires(Permission.ManageCustomers)]
public sealed record DisconnectAccountCommand(Guid CustomerId) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"customer:{CustomerId}";
}

internal sealed class SaveShopProfileCommandHandler(AccountDesk desk) : ICommandHandler<SaveShopProfileCommand, string>
{
    public async Task<Result<string>> HandleAsync(SaveShopProfileCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var name = checks.OptionalText(command.Name, "name", "The name", 100);
        var phone = checks.OptionalText(command.Phone, "phone", "The phone number", 20);
        checks.That(phone is null || PhoneNumber.IsValid(phone), "phone", "This is not a phone number.");
        if (checks.Error is { } error)
        {
            return error;
        }

        return await desk.ChangeAsync<string>(account =>
        {
            account.Change(name, phone);
            return Task.FromResult<Result<string>>("");
        }, ct);
    }
}

internal sealed class SaveShopAddressCommandHandler(AccountDesk desk) : ICommandHandler<SaveShopAddressCommand, string>
{
    private const int Most = 10;

    public async Task<Result<string>> HandleAsync(SaveShopAddressCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var (name, phone, street) = (checks.Text(command.Name, "name", "The name", 100), checks.Text(command.Phone, "phone", "The phone number", 20), checks.Text(command.Street, "street", "The address", 300));
        checks.That(PhoneNumber.IsValid(phone), "phone", "This is not a phone number.");
        var hasPlace = !string.IsNullOrEmpty(command.Ward ?? command.Province);
        if (hasPlace)
        {
            ContactInput.CheckPlace(command.Province, command.Ward, "ward", checks);
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        return await desk.ChangeAsync<string>(account =>
        {
            if (account.Addresses.Count(a => a.Id != command.Id) >= Most)
            {
                return Task.FromResult<Result<string>>(AccountErrors.TooManyAddresses);
            }

            account.Save(new ShopAddress(command.Id, name, phone, street, hasPlace ? command.Ward : null, hasPlace ? command.Province : null));
            return Task.FromResult<Result<string>>("");
        }, ct);
    }
}

internal sealed class RemoveShopAddressCommandHandler(AccountDesk desk) : ICommandHandler<RemoveShopAddressCommand, string>
{
    public Task<Result<string>> HandleAsync(RemoveShopAddressCommand command, CancellationToken ct) => desk.ChangeAsync<string>(account =>
    {
        account.RemoveAddress(command.Id);
        return Task.FromResult<Result<string>>("");
    }, ct);
}

internal sealed class SaveWishesCommandHandler(AccountDesk desk, IShopAccountRepository accounts, IReadDb db, ICatalog catalog, TimeProvider clock) : ICommandHandler<SaveWishesCommand, string>
{
    private const int Most = 200;

    public Task<Result<string>> HandleAsync(SaveWishesCommand command, CancellationToken ct) => desk.ChangeAsync<string>(async account =>
    {
        var (add, remove) = ((command.Add ?? []).Distinct().Take(Most).ToList(), (command.Remove ?? []).Take(Most).ToList());
        await accounts.RemoveWishesAsync(account.Id, remove, ct);
        var known = await db.Query<ShopWish>().Where(w => w.AccountId == account.Id).Select(w => w.ProductId).ToListAsync(ct);
        // A product that is gone, or a made-up ID, is simply not remembered.
        var real = await catalog.GetProductNamesAsync([.. add.Except(known)], ct);
        if (known.Count + real.Count > Most)
        {
            return AccountErrors.TooManyWishes;
        }

        foreach (var productId in real.Keys)
        {
            accounts.Add(ShopWish.Create(account.Id, productId, clock.GetUtcNow()));
        }

        return "";
    }, ct);
}

internal sealed class ClaimOrderCommandHandler(AccountDesk desk, IOrderRepository orders, IReadDb db) : ICommandHandler<ClaimOrderCommand, string>
{
    public Task<Result<string>> HandleAsync(ClaimOrderCommand command, CancellationToken ct) => desk.ChangeAsync<string>(async account =>
    {
        // A link from the number and the phone number is not enough: the label of a parcel shows both.
        if (await TrackOrderQueryHandler.FindAsync(db, command.Token, ct) is not { } found || !TrackOrderQueryHandler.IsOwn(found, command.Token) || await orders.LockAsync(found.Id, ct) is not { } order)
        {
            return WebShopErrors.TrackingNotFound;
        }

        if (await db.Query<OrderContact>().AnyAsync(c => c.OrderId == order.Id && c.RemovedAt != null, ct))
        {
            // Whoever it was asked to be forgotten.
            return WebShopErrors.TrackingNotFound;
        }

        if (order.AccountId is { } owner && owner != account.Id)
        {
            return AccountErrors.OrderTaken;
        }

        order.BelongTo(account.Id);
        return "";
    }, ct);
}

internal sealed class OpenOwnOrderCommandHandler(AccountDesk desk, IOrderRepository orders, IReadDb db) : ICommandHandler<OpenOwnOrderCommand, string>
{
    public async Task<Result<string>> HandleAsync(OpenOwnOrderCommand command, CancellationToken ct)
    {
        if (!TrackingToken.IsValid(command.TrackingToken))
        {
            return Error.InvalidField("trackingToken", "The secret for the link needs 32 random bytes.");
        }

        return await desk.ChangeAsync<string>(async account =>
        {
            var id = await db.Query<Order>().Where(o => o.Number == command.Number && o.AccountId == account.Id && o.Channel == OrderChannel.Online).Select(o => (Guid?)o.Id).SingleOrDefaultAsync(ct);
            if (id is null || await orders.LockAsync(id.Value, ct) is not { } order || order.AccountId != account.Id)
            {
                return AccountErrors.OrderNotYours;
            }

            order.OpenFromAccount(TrackingToken.Hash(command.TrackingToken!));
            return "";
        }, ct);
    }
}

/// <summary>Codes for the counter. They work for a few minutes and once.</summary>
internal static class ConnectCodes
{
    public const string Kind = "shop-connect";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    /// <summary>Without signs that look alike.</summary>
    private const string Signs = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    public static string New() => RandomNumberGenerator.GetString(Signs, 8);

    public static string Clean(string? code) => string.Concat((code ?? "").ToUpperInvariant().Where(char.IsAsciiLetterOrDigit));
}

internal sealed class MakeConnectCodeCommandHandler(AccountDesk desk, ITemporaryNotes notes) : ICommandHandler<MakeConnectCodeCommand, string>
{
    private const int MostInWindow = 20;

    public async Task<Result<string>> HandleAsync(MakeConnectCodeCommand command, CancellationToken ct)
    {
        if (await desk.FindIdAsync(ct) is not { } accountId)
        {
            return AccountErrors.SignedOut;
        }

        if (!await notes.MayTryAsync("shop-connect-make", accountId.ToString(), MostInWindow, ConnectCodes.Lifetime, ct))
        {
            return AccountErrors.TooManyTries;
        }

        var code = ConnectCodes.New();
        await notes.AddAsync(ConnectCodes.Kind, AccountDesk.Hash(code), accountId.ToString(), ConnectCodes.Lifetime, most: 1, ct);
        return code;
    }
}

internal sealed class RemoveShopAccountCommandHandler(AccountDesk desk, IShopAccountRepository accounts, IVisitorCookie cookie) : ICommandHandler<RemoveShopAccountCommand, string>
{
    public async Task<Result<string>> HandleAsync(RemoveShopAccountCommand command, CancellationToken ct)
    {
        var removed = await desk.ChangeAsync<string>(async account =>
        {
            await accounts.RemoveAsync(account.Id, ct);
            return "";
        }, ct);
        if (removed.IsSuccess)
        {
            cookie.Forget();
        }

        return removed;
    }
}

internal sealed class ConnectAccountCommandHandler(ICustomerRepository customers, IShopAccountRepository accounts, IReadDb db, ITemporaryNotes notes, ICurrentAccess access, IAuditLog audit) : ICommandHandler<ConnectAccountCommand, Guid>
{
    private const int MostTries = 20;

    public async Task<Result<Guid>> HandleAsync(ConnectAccountCommand command, CancellationToken ct)
    {
        if (!await notes.MayTryAsync("shop-connect-try", access.Get().Actor.Id.ToString(), MostTries, ConnectCodes.Lifetime, ct))
        {
            return AccountErrors.TooManyTries;
        }

        if (await customers.LockAsync(command.CustomerId, ct) is not { } customer)
        {
            return CustomerErrors.NotFound;
        }

        var owner = AccountDesk.Hash(ConnectCodes.Clean(command.Code));
        if (!Guid.TryParse((await notes.FindLatestAsync(ConnectCodes.Kind, owner, ct))?.Text, out var accountId) || await accounts.LockAsync(accountId, ct) is not { } account)
        {
            return AccountErrors.CardWrong;
        }

        if (account.CustomerId is { } other && other != customer.Id)
        {
            return AccountErrors.AlreadyConnected;
        }

        // Somebody would lose the prices of this customer without a word, and the old account would be forgotten by nobody (rule 10.10).
        if (await db.Query<ShopAccount>().AnyAsync(a => a.CustomerId == customer.Id && a.Id != accountId, ct))
        {
            return AccountErrors.HasOther;
        }

        await notes.ClearAsync(ConnectCodes.Kind, owner, ct);
        account.Connect(customer.Id);
        audit.Record(new AuditEvent("customer.account", "Customer", customer.Id.ToString(), "Connected a customer with their account in the web shop"));
        return customer.Id;
    }
}

internal sealed class DisconnectAccountCommandHandler(IShopAccountRepository accounts, IReadDb db, IAuditLog audit) : ICommandHandler<DisconnectAccountCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DisconnectAccountCommand command, CancellationToken ct)
    {
        foreach (var id in await db.Query<ShopAccount>().Where(a => a.CustomerId == command.CustomerId).Select(a => a.Id).ToListAsync(ct))
        {
            (await accounts.LockAsync(id, ct))?.Connect(null);
            audit.Record(new AuditEvent("customer.account", "Customer", command.CustomerId.ToString(), "Disconnected a customer from their account in the web shop"));
        }

        return command.CustomerId;
    }
}
