using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.Carriers.Bookings;

/// <summary>What somebody needs to order the pick-up of a parcel.</summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record GetParcelQuery(Guid OrderId) : IQuery<ParcelResponse>;

/// <param name="Carriers">Those that AnyShop can ask by itself. The one whose fee the customer paid comes first.</param>
/// <param name="Street">Empty if the reader may not see addresses. The order keeps the one it has.</param>
/// <param name="Weight">In grams, as far as the products know it.</param>
/// <param name="IsWeightGuessed">Some products have no weight, so the usual one counts for them.</param>
public sealed record ParcelResponse(
    IReadOnlyList<ParcelCarrier> Carriers, string? Street, string? Ward, string? Province, int Weight, bool IsWeightGuessed, int Length, int Width, int Height);

/// <param name="IsTest">Nobody comes, because it is the test system.</param>
public sealed record ParcelCarrier(Guid Id, string Name, bool IsTest);

/// <summary>Asks a connected carrier to come for the goods. They leave the stock when the carrier has them (rule 5.3).</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely.</param>
/// <param name="Street">Null keeps the address that the order has.</param>
/// <param name="MayOpen">The customer may look inside before paying.</param>
[Requires(Permission.ManageOnlineOrders)]
public sealed record BookCarrierCommand(
    Guid Id, Guid OrderId, Guid CarrierId, string? Street, string? Ward, string? Province, int? Weight, int? Length, int? Width, int? Height,
    bool MayOpen = false, string? Note = null) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"booking:{Id}";
}

/// <summary>Tells the carrier not to come. The goods are free again when it agrees.</summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record CancelBookingCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"booking:{Id}";
}

/// <summary>
/// Somebody has looked at a problem that the carrier does not solve. If the goods are still in the shop, the order is free
/// again, whatever the carrier thinks.
/// </summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record SettleBookingCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"booking:{Id}";
}

/// <summary>The label for the parcel, from the carrier. It shows the whole address, because the parcel needs it.</summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record GetLabelQuery(Guid BookingId) : IQuery<CarrierLabel>;

/// <summary>The outbox does the talking with the carrier.</summary>
internal static class CarrierWork
{
    public const string Booking = "carrier-booking";
}

internal sealed class GetParcelQueryHandler(IReadDb db, DeliveryQuotes quotes, ICatalog catalog, ICurrentAccess currentAccess) : IQueryHandler<GetParcelQuery, ParcelResponse>
{
    public async Task<Result<ParcelResponse>> HandleAsync(GetParcelQuery query, CancellationToken ct)
    {
        var access = currentAccess.Get();
        if (await db.Query<Order>().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == query.OrderId && o.Channel == OrderChannel.Online, ct) is not { } order || !access.CanUse(order.LocationId))
        {
            return OrderErrors.NotFound;
        }

        var contact = await db.Query<OrderContact>().SingleAsync(c => c.OrderId == order.Id, ct);
        var links = await db.Query<CarrierLink>().Where(c => c.Provider != null && c.RemovedAt == null).OrderBy(c => c.Name).ToListAsync(ct);
        var variants = await catalog.GetVariantsAsync([.. order.Lines.Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var box = await quotes.PackAsync(order.Lines.Select(l => (l.VariantId, l.Quantity)), variants.Value, ct);
        var seesContacts = access.Has(Permission.ViewContacts);
        return new ParcelResponse([.. links.OrderBy(c => c.Id != order.CarrierId).Select(c => new ParcelCarrier(c.Id, c.Name, c.Environment != nameof(CarrierEnvironment.Live)))],
            seesContacts ? contact.Street : null, seesContacts ? contact.Ward : null, seesContacts ? contact.Province : null,
            box.Weight, variants.Value.Values.Any(v => v is { Weight: null, IsBundle: false }), box.Length, box.Width, box.Height);
    }
}

internal sealed class BookCarrierCommandHandler(OnlineDesk desk, IOnlineOrderRepository online, IInventory inventory, IOutbox outbox, IUnitOfWork unitOfWork, ICurrentAccess access, IAuditLog audit, TimeProvider clock)
    : ICommandHandler<BookCarrierCommand, Guid>
{
    private const int MostGrams = 1_000_000;
    private const int MostCentimeters = 200;

    public async Task<Result<Guid>> HandleAsync(BookCarrierCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        checks.That(command.Weight is > 0 and <= MostGrams, "weight", "Say what the parcel weighs, in grams.");
        foreach (var (size, field) in new[] { (command.Length, "length"), (command.Width, "width"), (command.Height, "height") })
        {
            checks.That(size is > 0 and <= MostCentimeters, field, "A whole number of centimeters, at most 200.");
        }

        // GHTK takes the shortest text of all.
        var note = checks.OptionalText(command.Note, "note", "The note", 120);
        var street = command.Street is null ? null : checks.Text(command.Street, "street", "The street", 300);
        if (street is not null)
        {
            ContactInput.CheckPlace(command.Province, command.Ward, "ward", checks);
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        if (street is not null && !access.Get().Has(Permission.ViewContacts))
        {
            // Whoever may not read an address may not replace it either.
            return AccessErrors.NotAllowed;
        }

        var locked = await desk.LockOwnAsync(command.OrderId, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var order = locked.Value;
        var box = new ParcelBox(command.Weight!.Value, command.Length!.Value, command.Width!.Value, command.Height!.Value);
        if (await online.FindBookingAsync(command.Id, ct) is { } existing)
        {
            return (existing.OrderId, existing.CarrierId, existing.Weight, existing.Length, existing.Width, existing.Height, existing.MayOpen, existing.Note)
                == (order.Id, command.CarrierId, box.Weight, box.Length, box.Width, box.Height, command.MayOpen, note) ? order.Id : RequestFingerprint.Reused;
        }

        if (order.Delivery != DeliveryMethod.Delivery)
        {
            return OnlineOrderErrors.ForPickup;
        }

        if (await online.FindCarrierAsync(command.CarrierId, ct) is not { Provider: not null } link)
        {
            return CarrierErrors.NotConnected;
        }

        var contact = (await online.FindContactAsync(order.Id, ct))!;
        if (street is not null)
        {
            if (contact.CorrectAddress(street, command.Ward!, command.Province!))
            {
                audit.Record(new AuditEvent("contact.changed", "Order", order.Id.ToString(), $"Changed the address of the order {order.Number}"));
            }
        }
        else if (contact.Ward is null)
        {
            return Error.InvalidField("ward", "This address has no ward yet, so the carrier cannot find it. Somebody who may see addresses has to complete it.");
        }

        // Nobody can put it into a parcel yet.
        if ((await inventory.GetOrdersWithMissingGoodsAsync([order.Id], ct)).Count > 0)
        {
            return OnlineOrderErrors.MissesGoods;
        }

        var due = await desk.GetDueAsync(order, ct);
        var booked = order.Book(due);
        if (!booked.IsSuccess)
        {
            return booked.Error;
        }

        online.Add(CarrierBooking.Create(command.Id, order, link.Id, due, box, command.MayOpen, note, access.Get().Actor, clock.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(ct);
        outbox.Add(CarrierWork.Booking, command.Id);
        audit.Record(new AuditEvent("carrier.booked", "Order", order.Id.ToString(), $"Asked the carrier \"{link.Name}\" to come for the order {order.Number}"));
        return order.Id;
    }
}

internal sealed class CancelBookingCommandHandler(OnlineDesk desk, IOutbox outbox, IAuditLog audit) : ICommandHandler<CancelBookingCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CancelBookingCommand command, CancellationToken ct)
    {
        var locked = await desk.LockBookingAsync(command.Id, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var (order, booking) = locked.Value;
        if (booking.Status == CarrierBookingStatus.Gone)
        {
            return OnlineOrderErrors.HandedOver;
        }

        if (booking.Status is CarrierBookingStatus.Waiting or CarrierBookingStatus.Booked)
        {
            booking.Stop();
            await outbox.WakeAsync(CarrierWork.Booking, booking.Id, ct);
            audit.Record(new AuditEvent("carrier.stopped", "Order", order.Id.ToString(), $"Told the carrier not to come for the order {order.Number}"));
        }

        return order.Id;
    }
}

internal sealed class SettleBookingCommandHandler(OnlineDesk desk, IAuditLog audit, TimeProvider clock) : ICommandHandler<SettleBookingCommand, Guid>
{
    private static readonly Error Nothing = Error.Conflict("no_problem", "The carrier works on this parcel, and there is no problem to decide.");

    public async Task<Result<Guid>> HandleAsync(SettleBookingCommand command, CancellationToken ct)
    {
        var locked = await desk.LockBookingAsync(command.Id, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var (order, booking) = locked.Value;
        if (booking.IsOpen)
        {
            if (booking.Problem is null)
            {
                return Nothing;
            }

            booking.Cancel("Somebody in the shop said that the carrier does not have it.", clock.GetUtcNow());
            order.Unbook();
            audit.Record(new AuditEvent("carrier.given-up", "Order", order.Id.ToString(), $"Said that the carrier does not have the order {order.Number}, and freed it"));
        }
        else if (booking.NeedsLook)
        {
            booking.Calm();
            audit.Record(new AuditEvent("carrier.seen", "Order", order.Id.ToString(), $"Looked at the problem with the parcel of the order {order.Number}"));
        }

        return order.Id;
    }
}

internal sealed class GetLabelQueryHandler(IReadDb db, CarrierAccounts accounts, ICurrentAccess access) : IQueryHandler<GetLabelQuery, CarrierLabel>
{
    private static readonly Error NoLabel = Error.Conflict("no_label", "The carrier has not accepted this parcel, so there is no label.");

    public async Task<Result<CarrierLabel>> HandleAsync(GetLabelQuery query, CancellationToken ct)
    {
        var found = await db.Query<CarrierBooking>().Where(b => b.Id == query.BookingId)
            .Join(db.Query<Order>(), b => b.OrderId, o => o.Id, (b, o) => new { Booking = b, o.LocationId })
            .Join(db.Query<CarrierLink>(), x => x.Booking.CarrierId, c => c.Id, (x, c) => new { x.Booking, x.LocationId, Link = c }).SingleOrDefaultAsync(ct);
        if (found is null || !access.Get().CanUse(found.LocationId))
        {
            return OnlineOrderErrors.ShipmentNotFound;
        }

        if (found.Booking is not { Status: CarrierBookingStatus.Booked or CarrierBookingStatus.Gone, TrackingCode: { } code })
        {
            return NoLabel;
        }

        if (accounts.Find(found.Link.Provider) is not { } carrier || accounts.Open(found.Link) is not { } account)
        {
            return CarrierErrors.NotConnected;
        }

        var label = await carrier.GetLabelAsync(account, code, ct);
        return label.Value is { } value ? value : label.Refusal is { } why ? CarrierErrors.Refused(why) : CarrierErrors.NoAnswer;
    }
}
