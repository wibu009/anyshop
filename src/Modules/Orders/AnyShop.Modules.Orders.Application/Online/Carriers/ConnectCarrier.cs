using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online.Carriers.Bookings;
using AnyShop.Modules.Orders.Domain.Online;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.Carriers;

/// <summary>The carriers that AnyShop can talk to by itself.</summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record GetKnownCarriersQuery : IQuery<KnownCarriers>;

/// <param name="CanKeepSecrets">False if the server has no key for secrets.</param>
/// <param name="FeeWithout">What customers pay if no carrier answers or goes there.</param>
public sealed record KnownCarriers(bool CanKeepSecrets, decimal FeeWithout, IReadOnlyList<CarrierEnvironment> Environments, IReadOnlyList<CarrierInfo> Carriers);

/// <summary>Where the carrier can fetch goods. The owner chooses one of these places before connecting.</summary>
/// <param name="Token">The key of the shop's account at the carrier. It is used once and not saved.</param>
[OwnerOnly]
public sealed record FindPickUpsCommand(string Provider, CarrierEnvironment? Environment, string? Token, string? Code) : ICommand<IReadOnlyList<PickUpPlace>>;

/// <param name="Id">Chosen by the client, so it can repeat the command safely.</param>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record ConnectCarrierCommand(Guid Id, string Provider, CarrierEnvironment? Environment, string? Token, string? Code, string? PickUpId) : ICommand<Guid>;

/// <summary>Another key for the same account, for example because the old one is over. Everything that is on the way goes on.</summary>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record ReplaceCarrierKeyCommand(Guid Id, string? Token, string? Code) : ICommand<Guid>;

/// <param name="IsForCheckout">Customers see and pay the fee of this carrier.</param>
[OwnerOnly]
[PausedInEmergency]
public sealed record UseCarrierForCheckoutCommand(Guid Id, bool IsForCheckout) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "carriers";
}

internal static class CarrierErrors
{
    public static readonly Error Unknown = Error.NotFound("AnyShop does not know this carrier.");
    public static readonly Error NoKey = Error.Conflict("no_secret_key", "The server has no key for secrets yet, so it cannot keep this one. docs/OPERATIONS.md says how to set it.");
    public static readonly Error NoAnswer = Error.Conflict("carrier_silent", "The carrier does not answer at the moment. Nothing was saved. Try again in a few minutes.");
    public static readonly Error NotConnected = Error.Conflict("carrier_not_connected", "This carrier is not connected any more. Connect it again on the page \"Carriers\".");

    public static Error Refused(string why) => Error.Conflict("carrier_refused", $"The carrier says: {why}");

    public static Error WrongCurrency(string name, string currency) => Error.Conflict("wrong_currency", $"{name} only works in its own country, and this shop calculates in {currency}.");
}

internal sealed class GetKnownCarriersQueryHandler(CarrierAccounts accounts, CarrierRules rules, ISecretBox secrets, ISettings settings, Currency currency) : IQueryHandler<GetKnownCarriersQuery, KnownCarriers>
{
    public async Task<Result<KnownCarriers>> HandleAsync(GetKnownCarriersQuery query, CancellationToken ct) =>
        new KnownCarriers(secrets.IsReady, await settings.GetAsync(WebShop.DeliveryFee, ct), rules.Environments, [.. accounts.All.Select(c => c.Info).Where(c => c.Currency == currency.Code)]);
}

/// <summary>Asks the carrier with a key that somebody just typed.</summary>
internal sealed class CarrierDoor(CarrierAccounts accounts, CarrierRules rules, ISecretBox secrets, Currency currency)
{
    public async Task<Result<(ICarrier Carrier, CarrierAccount Account, IReadOnlyList<PickUpPlace> Places)>> KnockAsync(
        string provider, CarrierEnvironment? environment, string? token, string? code, CancellationToken ct)
    {
        if (accounts.Find(provider) is not { } carrier)
        {
            return CarrierErrors.Unknown;
        }

        if (!secrets.IsReady)
        {
            return CarrierErrors.NoKey;
        }

        if (carrier.Info.Currency != currency.Code)
        {
            return CarrierErrors.WrongCurrency(carrier.Info.Name, currency.Code);
        }

        var checks = new InputChecks();
        checks.That(environment is { } e && rules.Environments.Contains(e), "environment", "Choose the test system or the real one.");
        var key = checks.Text(token, "token", "The key", 200);
        checks.That(IsPlain(key), "token", "The key has letters that no key has. Copy it again.");
        var name = checks.OptionalText(code, "code", "The code of the shop", 50);
        checks.That(name is null || IsPlain(name), "code", "This code has letters that no code has. Copy it again.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var account = new CarrierAccount(environment!.Value, key, name, PickUpId: "");
        var places = await carrier.GetPickUpsAsync(account, ct);
        return places switch
        {
            { Value: { Count: > 0 } found } => (carrier, account, found),
            { Value: not null } => Error.InvalidField("token", $"The key is right, but {carrier.Info.Name} has no place yet where it can fetch your goods. Add one there first."),
            { Refusal: { } why } => Error.InvalidField("token", $"{carrier.Info.Name} says: {why}"),
            _ => CarrierErrors.NoAnswer,
        };
    }

    /// <summary>It becomes a line of the request, so it must not contain a new line or anything else that is not printed.</summary>
    private static bool IsPlain(string text) => text.All(c => c is > ' ' and <= '~');
}

internal sealed class FindPickUpsCommandHandler(CarrierDoor door) : ICommandHandler<FindPickUpsCommand, IReadOnlyList<PickUpPlace>>
{
    public async Task<Result<IReadOnlyList<PickUpPlace>>> HandleAsync(FindPickUpsCommand command, CancellationToken ct)
    {
        var opened = await door.KnockAsync(command.Provider, command.Environment, command.Token, command.Code, ct);
        return opened.IsSuccess ? Result.From(opened.Value.Places) : opened.Error;
    }
}

internal sealed class ConnectCarrierCommandHandler(CarrierDoor door, IOnlineOrderRepository online, IReadDb db, ISecretBox secrets, IUnitOfWork unitOfWork, IAuditLog audit, TimeProvider clock)
    : ICommandHandler<ConnectCarrierCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ConnectCarrierCommand command, CancellationToken ct)
    {
        if (await db.Query<CarrierLink>().AnyAsync(c => c.Id == command.Id && c.RemovedAt == null && c.Provider == command.Provider, ct))
        {
            // The answer to the first try got lost.
            return command.Id;
        }

        // A key that does not work is found now, and not when the first customer orders. It happens before the transaction.
        var opened = await door.KnockAsync(command.Provider, command.Environment, command.Token, command.Code, ct);
        if (!opened.IsSuccess)
        {
            return opened.Error;
        }

        var (carrier, account, places) = opened.Value;
        if (places.FirstOrDefault(p => p.Id == command.PickUpId) is not { } place)
        {
            return Error.InvalidField("pickUpId", "Choose where the carrier fetches the goods.");
        }

        return await unitOfWork.InTransactionAsync<Guid>("carriers", async () =>
        {
            if (command.Id == Guid.Empty || await db.Query<CarrierLink>().AnyAsync(c => c.Id == command.Id || (c.RemovedAt == null && c.Name.ToLower() == carrier.Info.Name.ToLower()), ct))
            {
                return Error.Conflict("carrier_connected", $"{carrier.Info.Name} is connected already. Disconnect it first to use another account.");
            }

            var text = $"{place.Name}, {place.Address}";
            online.Add(CarrierLink.Connect(command.Id, carrier.Info.Key, carrier.Info.Name, account.Environment.ToString(), account.Code,
                secrets.Close(CarrierSecrets.PurposeOf(command.Id), account.Token), place.Id, text.Length <= 300 ? text : text[..300], clock.GetUtcNow()));
            audit.Record(new AuditEvent("carrier.added", "Carrier", command.Id.ToString(), $"Connected the carrier \"{carrier.Info.Name}\" ({account.Environment})"));
            return command.Id;
        }, ct);
    }
}

internal sealed class ReplaceCarrierKeyCommandHandler(CarrierDoor door, IOnlineOrderRepository online, IReadDb db, ISecretBox secrets, IOutbox outbox, IUnitOfWork unitOfWork, IAuditLog audit)
    : ICommandHandler<ReplaceCarrierKeyCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ReplaceCarrierKeyCommand command, CancellationToken ct)
    {
        if (await db.Query<CarrierLink>().SingleOrDefaultAsync(c => c.Id == command.Id && c.RemovedAt == null && c.Provider != null, ct) is not { } known)
        {
            return CarrierErrors.NotConnected;
        }

        var opened = await door.KnockAsync(known.Provider!, Enum.Parse<CarrierEnvironment>(known.Environment!), command.Token, command.Code, ct);
        if (!opened.IsSuccess)
        {
            return opened.Error;
        }

        if (opened.Value.Places.All(p => p.Id != known.PickUpId))
        {
            return Error.InvalidField("token", "This key belongs to another account, or the place where the carrier fetches the goods is gone. Disconnect the carrier to use another account.");
        }

        return await unitOfWork.InTransactionAsync<Guid>("carriers", async () =>
        {
            if (await online.FindCarrierAsync(command.Id, ct) is not { } link)
            {
                return CarrierErrors.NotConnected;
            }

            link.ChangeKey(opened.Value.Account.Code, secrets.Close(CarrierSecrets.PurposeOf(link.Id), opened.Value.Account.Token));
            foreach (var id in await db.Query<CarrierBooking>().Where(b => b.CarrierId == link.Id && b.ClosedAt == null).Select(b => b.Id).ToListAsync(ct))
            {
                await outbox.WakeAsync(CarrierWork.Booking, id, ct);
            }

            audit.Record(new AuditEvent("carrier.key-changed", "Carrier", link.Id.ToString(), $"Entered another key for the carrier \"{link.Name}\""));
            return link.Id;
        }, ct);
    }
}

internal sealed class UseCarrierForCheckoutCommandHandler(IOnlineOrderRepository online, IAuditLog audit) : ICommandHandler<UseCarrierForCheckoutCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(UseCarrierForCheckoutCommand command, CancellationToken ct)
    {
        if (await online.FindCarrierAsync(command.Id, ct) is not { Provider: not null } link)
        {
            return CarrierErrors.NotConnected;
        }

        if (link.IsForCheckout != command.IsForCheckout)
        {
            link.UseForCheckout(command.IsForCheckout);
            audit.Record(new AuditEvent("carrier.changed", "Carrier", link.Id.ToString(), command.IsForCheckout ? $"The web shop asks \"{link.Name}\" for the fee" : $"The web shop does not ask \"{link.Name}\" for the fee any more"));
        }

        return link.Id;
    }
}
