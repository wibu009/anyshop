using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Repairs;
using AnyShop.Modules.Orders.Domain.Returns;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Repairs;

/// <summary>Somebody brings something, sold here or not (rule 7.12).</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="OrderLineId">What the shop sold. Then the server knows what it is.</param>
/// <param name="Item">What it is, if the shop did not sell it.</param>
/// <param name="IsUnderWarranty">The shop repairs it for free. Refused if the warranty is over.</param>
/// <param name="TrackingToken">The secret for the customer's link. The page makes it and shows the link once.</param>
[Requires(Permission.RepairGoods)]
public sealed record TakeInRepairCommand(
    Guid Id, Guid LocationId, string? CustomerName, string? Phone, Guid? OrderLineId, string? Item, string? Serial, bool IsUnderWarranty, string? Fault, string? Accessories, decimal? Estimate,
    DateOnly? PromisedOn, string? TrackingToken) : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"repair:{Id}";
}

internal sealed class TakeInRepairCommandHandler(
    IRepairRepository repairs, IOrderRepository orders, IInventory inventory, IRepairStock stock, IReadDb db, ISettings settings, ICurrentActor actor, Currency currency, TimeProvider clock) : ICommandHandler<TakeInRepairCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(TakeInRepairCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var name = checks.Text(command.CustomerName, "customerName", "The name", 100);
        var phone = checks.Text(command.Phone, "phone", "The phone number", 20);
        checks.That(PhoneNumber.IsValid(phone), "phone", "This is not a phone number.");
        var item = command.OrderLineId is null ? checks.Text(command.Item, "item", "What it is", 200) : null;
        var serial = checks.OptionalText(command.Serial, "serial", "The serial number", 64);
        var fault = checks.Text(command.Fault, "fault", "What is wrong with it", 1000);
        var accessories = checks.OptionalText(command.Accessories, "accessories", "What came with it", 500);
        currency.CheckUnitAmount(checks, command.Estimate ?? 0, "estimate", "The estimate");
        checks.That(command.PromisedOn is null or { Year: >= 2000 and <= 2200 }, "promisedOn", "Choose a day.");
        checks.That(TrackingToken.IsValid(command.TrackingToken), "trackingToken", "The secret for the link needs 32 random bytes.");
        checks.That(!command.IsUnderWarranty || command.OrderLineId is not null, "isUnderWarranty", "Only something that the shop sold can be under warranty. Find the sale first.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var tracking = TrackingToken.Hash(command.TrackingToken!);
        var fingerprint = RequestFingerprint.Of(new { command.LocationId, name, phone, command.OrderLineId, item, serial, command.IsUnderWarranty, fault, accessories, command.Estimate, command.PromisedOn, tracking });
        if (await repairs.LockAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        // What the shop promised with a sale stays, whatever it does now (rule 9.1).
        if (!command.IsUnderWarranty && !await settings.GetAsync(ShopFormat.UsesRepairs, ct))
        {
            return RepairErrors.Off;
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var now = clock.GetUtcNow();
        if (command.OrderLineId is { } lineId)
        {
            // Two people cannot take in the same piece, and nobody gets money back for it in the same moment.
            if (await db.Query<Order>().Where(o => o.Lines.Any(l => l.Id == lineId)).Select(o => (Guid?)o.Id).SingleOrDefaultAsync(ct) is not { } orderId)
            {
                return RepairErrors.SaleNotFound;
            }

            await orders.LockAsync(orderId, ct);
            var sold = await CheckSaleAsync(lineId, command.IsUnderWarranty, now, ct);
            if (!sold.IsSuccess)
            {
                return sold.Error;
            }

            (item, serial) = (sold.Value.Item, sold.Value.Serial ?? serial);
        }

        var key = OrderContact.KeyOf(phone);
        var customerId = await db.Query<Customer>().Where(c => c.PhoneKey == key && c.RemovedAt == null).Select(c => (Guid?)c.Id).SingleOrDefaultAsync(ct);
        repairs.Add(Repair.TakeIn(command.Id, await orders.NextNumberAsync("R", ct), command.LocationId, customerId,
            new RepairIntake(name, phone, key, item!, serial, command.OrderLineId, command.IsUnderWarranty, fault, accessories, command.IsUnderWarranty || command.Estimate == 0 ? null : command.Estimate, command.PromisedOn, tracking),
            actor.Get(), fingerprint, now));
        return SaveOutcome.Created;
    }

    private async Task<Result<(string Item, string? Serial)>> CheckSaleAsync(Guid lineId, bool isUnderWarranty, DateTimeOffset now, CancellationToken ct)
    {
        var sold = await db.Query<Order>().Where(o => o.HandedOverAt != null).SelectMany(o => o.Lines, (o, l) => new { o.HandedOverAt, Line = l }).Where(x => x.Line.Id == lineId)
            .Select(x => new { x.HandedOverAt, x.Line, x.Line.OrderId, Returned = db.Query<ReturnLine>().Where(r => r.OrderLineId == lineId).Sum(r => r.Quantity) }).SingleOrDefaultAsync(ct);
        if (sold is null)
        {
            return RepairErrors.SaleNotFound;
        }

        if (sold.Returned >= sold.Line.Quantity)
        {
            return RepairErrors.CameBack;
        }

        if (sold.Line.UnitId is { } unitId && (await stock.GetStillSoldAsync([(unitId, sold.OrderId)], ct)).Count == 0)
        {
            return RepairErrors.HasAnotherOwner;
        }

        // Of two equal lamps, both can be broken. A piece with a serial number is only one.
        var open = await db.Query<Repair>().Where(r => r.OrderLineId == lineId && r.ClosedAt == null).Select(r => r.Number).ToListAsync(ct);
        if (open.Count >= sold.Line.Quantity - sold.Returned)
        {
            return RepairErrors.IsHere(open[0]);
        }

        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        var until = Warranty.EndOf(calendar, sold.HandedOverAt, sold.Line.WarrantyMonths);
        return isUnderWarranty && !(until >= calendar.DayOf(now)) ? RepairErrors.WarrantyOver(until)
            : (sold.Line.Options.Length > 0 ? $"{sold.Line.ProductName} ({sold.Line.Options})"[..Math.Min(200, sold.Line.ProductName.Length + sold.Line.Options.Length + 3)] : sold.Line.ProductName, sold.Line.Serial);
    }
}
