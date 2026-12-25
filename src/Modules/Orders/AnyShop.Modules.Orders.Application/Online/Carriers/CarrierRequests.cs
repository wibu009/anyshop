using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Application;
using AnyShop.Common.Domain.Results;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online.Carriers.Bookings;
using AnyShop.Modules.Orders.Application.Online.ReportDelivery;
using AnyShop.Modules.Orders.Application.Online.SendOrder;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.Carriers;

/// <summary>Carriers that report by themselves where the goods are.</summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record GetCarriersQuery : IQuery<IReadOnlyList<CarrierResponse>>;

/// <param name="CanRead">False if the key of the server changed. Then no message counts until somebody connects the carrier again.</param>
/// <param name="Provider">Empty for a carrier that only reports by itself.</param>
/// <param name="Problem">Why it does not talk to the shop any more.</param>
/// <param name="PickUp">Where the carrier fetches the goods.</param>
public sealed record CarrierResponse(
    Guid Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? LastMessageAt, bool CanRead, string? Provider, string? Environment, string? PickUp, bool IsForCheckout, string? Problem);

/// <param name="Id">Chosen by the client. It is a part of the address where the carrier sends its messages.</param>
/// <param name="Name">The same as on the shipments.</param>
/// <param name="Secret">Both sides sign with it. Nobody sees it again.</param>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record AddCarrierCommand(Guid Id, string? Name, string? Secret) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "carriers";
}

/// <summary>Its messages do not count any more. Shipments stay as they are.</summary>
/// <param name="EvenWithParcels">Nobody follows the parcels any more that are still with this carrier.</param>
[OwnerOnly]
[Confirmed]
public sealed record RemoveCarrierCommand(Guid Id, bool EvenWithParcels = false) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "carriers";
}

/// <summary>A message that claims to come from a carrier. Its signature decides, not who sent it.</summary>
/// <param name="Time">Seconds since 1970, as in the signature, so nobody can send an old message again.</param>
/// <param name="Signature">HMAC-SHA256 of "time.body" with the secret, in hexadecimal digits.</param>
[Public]
public sealed record ReceiveCarrierMessageCommand(Guid CarrierId, string? Time, string? Signature, string Body) : ICommand<bool>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"carrier:{CarrierId}";
}

/// <param name="Id">The carrier can send the same message again. It counts once.</param>
/// <param name="Step">AtPlace, OutForDelivery, Delayed, Delivered, Failed or TryAgain.</param>
/// <param name="ArriveUntil">When the goods should arrive, as the carrier thinks now.</param>
public sealed record CarrierMessage(Guid Id, string? TrackingCode, string? Step, string? Place, string? Note, DateOnly? ArriveUntil);

internal sealed class GetCarriersQueryHandler(IReadDb db, ISecretBox secrets) : IQueryHandler<GetCarriersQuery, IReadOnlyList<CarrierResponse>>
{
    public async Task<Result<IReadOnlyList<CarrierResponse>>> HandleAsync(GetCarriersQuery query, CancellationToken ct) =>
        (await db.Query<CarrierLink>().Where(c => c.RemovedAt == null).OrderBy(c => c.Name).ToListAsync(ct))
            .ConvertAll(c => new CarrierResponse(c.Id, c.Name, c.CreatedAt, c.LastMessageAt, secrets.Open(CarrierSecrets.PurposeOf(c.Id), c.Secret) is not null,
                c.Provider, c.Environment, c.PickUpText, c.IsForCheckout, c.Problem));
}

internal sealed class AddCarrierCommandHandler(IOnlineOrderRepository online, IReadDb db, ISecretBox secrets, IAuditLog audit, TimeProvider clock) : ICommandHandler<AddCarrierCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(AddCarrierCommand command, CancellationToken ct)
    {
        if (!secrets.IsReady)
        {
            return CarrierErrors.NoKey;
        }

        var link = CarrierLink.Create(command.Id, command.Name, command.Secret, secret => secrets.Close(CarrierSecrets.PurposeOf(command.Id), secret), clock.GetUtcNow());
        if (!link.IsSuccess)
        {
            return link.Error;
        }

        var others = await db.Query<CarrierLink>().ToListAsync(ct);
        if (others.Find(c => c.Id == command.Id) is { RemovedAt: null } same && same.Name == link.Value.Name && secrets.Open(CarrierSecrets.PurposeOf(same.Id), same.Secret) == command.Secret)
        {
            // The answer to the first try got lost.
            return same.Id;
        }

        if (command.Id == Guid.Empty || string.Equals(link.Value.Name, SendOrderCommandHandler.OwnDelivery, StringComparison.OrdinalIgnoreCase)
            || others.Exists(c => c.Id == command.Id || (c.RemovedAt is null && string.Equals(c.Name, link.Value.Name, StringComparison.OrdinalIgnoreCase))))
        {
            return Error.InvalidField("name", "This carrier is connected already. Remove it first to give it another secret.");
        }

        online.Add(link.Value);
        audit.Record(new AuditEvent("carrier.added", "Carrier", command.Id.ToString(), $"Connected the carrier \"{link.Value.Name}\""));
        return command.Id;
    }
}

internal sealed class RemoveCarrierCommandHandler(IOnlineOrderRepository online, IReadDb db, IOutbox outbox, IAuditLog audit, TimeProvider clock) : ICommandHandler<RemoveCarrierCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RemoveCarrierCommand command, CancellationToken ct)
    {
        if (await online.FindCarrierAsync(command.Id, ct) is { } link)
        {
            var open = await db.Query<CarrierBooking>().Where(b => b.CarrierId == link.Id && b.ClosedAt == null).Select(b => b.Id).ToListAsync(ct);
            if (open.Count > 0 && !command.EvenWithParcels)
            {
                return Error.Conflict("carrier_busy", $"{link.Name} still has {open.Count} parcels or pick-ups of this shop. Cancel the pick-ups first. If you disconnect now, drivers may still come, and nobody follows these parcels any more.");
            }

            link.Remove(clock.GetUtcNow());
            // Orders that wait for this carrier must not wait forever.
            foreach (var id in open)
            {
                await outbox.WakeAsync(CarrierWork.Booking, id, ct);
            }

            audit.Record(new AuditEvent("carrier.removed", "Carrier", command.Id.ToString(), $"Disconnected the carrier \"{link.Name}\""));
        }

        return command.Id;
    }
}

/// <summary>The history names a carrier like a person, also after somebody disconnected it.</summary>
internal sealed class CarrierNames(IReadDb db) : IOtherActors
{
    public async Task<IReadOnlyDictionary<Guid, string>> FindNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Query<CarrierLink>().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, ct);
}

internal static class CarrierSecrets
{
    public static string PurposeOf(Guid carrierId) => $"carrier:{carrierId}";

    public static string Sign(string secret, string time, string body) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{time}.{body}")));
}

internal sealed class ReceiveCarrierMessageCommandHandler(
    IOnlineOrderRepository online, IOrderRepository orders, DeliveryReporter reporter, DeliveryDates dates, ISecretBox secrets, TimeProvider clock)
    : ICommandHandler<ReceiveCarrierMessageCommand, bool>
{
    /// <summary>Clocks differ, and a message can wait for a moment.</summary>
    private static readonly TimeSpan MostAge = TimeSpan.FromMinutes(10);

    private static readonly Error NotSigned = Error.Forbidden("The signature of this message is wrong or too old.");
    private static readonly Error Unreadable = Error.InvalidField("body", "This message is not in the format of docs/OPERATIONS.md.");
    private static readonly Error Unknown = Error.NotFound("No shipment of this carrier has this tracking code.");

    public async Task<Result<bool>> HandleAsync(ReceiveCarrierMessageCommand command, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (await online.FindCarrierAsync(command.CarrierId, ct) is not { Provider: null } link || !IsSigned(link, command, now))
        {
            return NotSigned;
        }

        if (Read(command.Body) is not { } message)
        {
            return Unreadable;
        }

        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, message.Id);
        var code = checks.Text(message.TrackingCode, "trackingCode", "The tracking code", 100);
        var place = checks.OptionalText(message.Place, "place", "The place", 100);
        var note = checks.OptionalText(message.Note, "note", "The note", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        link.Hear(now);
        if (await online.FindShipmentAsync(link.Name, code, ct) is not { } shipment || await orders.LockAsync(shipment.OrderId, ct) is not { } order)
        {
            return Unknown;
        }

        await online.ReloadAsync(shipment, ct);
        if (await online.FindStepAsync(message.Id, ct) is not null || (message.Step == nameof(DeliveryReport.Delivered) && shipment.Status == ShipmentStatus.Delivered))
        {
            return false;
        }

        var actor = new Actor(ActorType.Integration, link.Id, OnBehalfOfId: null);
        if (message.ArriveUntil is { } day && shipment.ClosedAt is null && await dates.GetTodayAsync(ct) is var today && day >= today && day <= today.AddDays(SendOrderCommandHandler.MostDays))
        {
            order.Expect(day, day);
        }

        switch (message.Step)
        {
            case nameof(DeliveryReport.Delivered) or nameof(DeliveryReport.Failed) or nameof(DeliveryReport.TryAgain):
                var reported = await reporter.ReportAsync(order, shipment, Enum.Parse<DeliveryReport>(message.Step), note ?? "The carrier could not deliver it", collected: null, actor, ct, message.Id);
                return reported.IsSuccess ? true : reported.Error;
            case nameof(DeliveryStepKind.AtPlace) or nameof(DeliveryStepKind.OutForDelivery) or nameof(DeliveryStepKind.Delayed) when shipment.ClosedAt is null:
                online.Add(DeliveryStep.Create(message.Id, order.Id, Enum.Parse<DeliveryStepKind>(message.Step), place, note, actor, now));
                return true;
            default:
                return shipment.ClosedAt is null ? Unreadable : OnlineOrderErrors.NotOnTheWay;
        }
    }

    private bool IsSigned(CarrierLink link, ReceiveCarrierMessageCommand command, DateTimeOffset now) =>
        long.TryParse(command.Time, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
        && Math.Abs(now.ToUnixTimeSeconds() - seconds) <= MostAge.TotalSeconds
        && secrets.Open(CarrierSecrets.PurposeOf(link.Id), link.Secret) is { } secret
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(CarrierSecrets.Sign(secret, command.Time!, command.Body)), Encoding.ASCII.GetBytes((command.Signature ?? "").ToLowerInvariant()));

    private static CarrierMessage? Read(string body)
    {
        try
        {
            return JsonSerializer.Deserialize<CarrierMessage>(body, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
