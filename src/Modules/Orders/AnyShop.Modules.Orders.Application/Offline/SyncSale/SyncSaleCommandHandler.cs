using System.Text.Json;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Offline;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Offline.SyncSale;

internal sealed class SyncSaleCommandHandler(
    IOfflineRepository offline, IOrderRepository orders, OfflineBooks books, IInventory inventory, ICurrentActor actor, TimeProvider clock)
    : ICommandHandler<SyncSaleCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(SyncSaleCommand command, CancellationToken ct)
    {
        var fingerprint = RequestFingerprint.Of(command);
        if (await offline.FindSaleAsync(command.Id, ct) is { } existing)
        {
            return existing.Fingerprint == fingerprint ? existing.Id : RequestFingerprint.Reused;
        }

        if (await orders.FindAsync(command.Id, ct) is not null)
        {
            return RequestFingerprint.Reused;
        }

        if (await offline.FindTillAsync(command.TillId, ct) is not { } till)
        {
            return OfflineErrors.TillNotFound;
        }

        var location = await inventory.CheckLocationAsync(till.LocationId, ct, alsoClosed: true);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var sale = OfflineSale.Receive(command.Id, till.Id, Shorten(command.Number!.Trim()), command.Total!.Value, command.SoldAt!.Value.ToUniversalTime(),
            command.SoldBy!.Value, JsonSerializer.Serialize(command), fingerprint, actor.Get(), clock.GetUtcNow());
        offline.Add(sale);
        if (till.Status != TillStatus.Allowed)
        {
            sale.Hold(till.Status == TillStatus.Blocked ? "The till is blocked." : "The owner has not allowed this till.");
            return sale.Id;
        }

        var recorded = await books.RecordAsync(sale, till, command, ct);
        if (!recorded.IsSuccess)
        {
            // The customer has the goods all the same, so the sale must not get lost.
            sale.Hold(recorded.Error.Message);
        }

        return sale.Id;
    }

    private static string Shorten(string number) => number[..Math.Min(number.Length, 20)];
}
