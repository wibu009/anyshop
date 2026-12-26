using Microsoft.EntityFrameworkCore;
using AnyShop.Modules.Orders.Domain.Marketplaces;
using System.Collections.ObjectModel;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>The steps that several commands for online orders have in common.</summary>
internal sealed class OnlineDesk(
    IOrderRepository orders, IOnlineOrderRepository online, ICatalog catalog, IInventory inventory, IPayments payments, OrderDebt debt, IUnitOfWork unitOfWork, ICurrentAccess access,
    IReadDb db, TimeProvider clock)
{
    /// <summary>Locks an online order that the current account may work on.</summary>
    public async Task<Result<Order>> LockAsync(Guid orderId, CancellationToken ct)
    {
        var order = await LockAnyAsync(orderId, ct);
        return !order.IsSuccess || order.Value.Channel == OrderChannel.Online ? order : OnlineOrderErrors.NotOnline;
    }

    /// <summary>For what people decide here. An order of a connected marketplace is decided there, and changes here by itself.</summary>
    public async Task<Result<Order>> LockOwnAsync(Guid orderId, CancellationToken ct)
    {
        var order = await LockAsync(orderId, ct);
        return order.IsSuccess && await IsFollowedAsync(orderId, ct) ? OnlineOrderErrors.OfMarketplace : order;
    }

    /// <summary>A connected marketplace says what happens with this order (rule 5.27).</summary>
    public Task<bool> IsFollowedAsync(Guid orderId, CancellationToken ct) =>
        db.Query<MarketplaceOrder>().AnyAsync(o => o.Id == orderId && o.Status == MarketplaceOrderStatus.Taken && db.Query<MarketplaceShop>().Any(s => s.Id == o.ShopId && s.RemovedAt == null), ct);

    /// <summary>Also a counter sale. The shop can owe money for both, and pays it back in the same way.</summary>
    public async Task<Result<Order>> LockAnyAsync(Guid orderId, CancellationToken ct) =>
        await orders.LockAsync(orderId, ct) is { } order && access.Get().CanUse(order.LocationId) ? order : OrderErrors.NotFound;

    /// <summary>Locks the order of a shipment, and then loads the shipment.</summary>
    /// <param name="alsoCourier">Whoever has the goods may finish the delivery, also after a move to another location.</param>
    public async Task<Result<(Order Order, Shipment Shipment)>> LockShipmentAsync(Guid shipmentId, CancellationToken ct, bool alsoCourier = false)
    {
        if (await online.FindShipmentAsync(shipmentId, ct) is not { } shipment)
        {
            return OnlineOrderErrors.ShipmentNotFound;
        }

        if (await orders.LockAsync(shipment.OrderId, ct) is not { } order)
        {
            return OnlineOrderErrors.ShipmentNotFound;
        }

        // It may have changed while this waited for the order.
        await online.ReloadAsync(shipment, ct);
        return access.Get().CanUse(order.LocationId) || (alsoCourier && shipment.CourierId == access.Get().Actor.Id) ? (order, shipment) : OnlineOrderErrors.ShipmentNotFound;
    }

    /// <summary>Locks the order of a booking, and then loads the booking.</summary>
    public async Task<Result<(Order Order, CarrierBooking Booking)>> LockBookingAsync(Guid bookingId, CancellationToken ct)
    {
        if (await online.FindBookingAsync(bookingId, ct) is not { } booking || await orders.LockAsync(booking.OrderId, ct) is not { } order || !access.Get().CanUse(order.LocationId))
        {
            return OnlineOrderErrors.ShipmentNotFound;
        }

        await online.ReloadAsync(booking, ct);
        return (order, booking);
    }

    /// <summary>Cancels the order and makes its goods available again. The order must be locked.</summary>
    public async Task<Result> CancelAsync(Order order, string reason, CancellationToken ct)
    {
        var cancelled = order.Cancel(reason, clock.GetUtcNow());
        if (!cancelled.IsSuccess)
        {
            return cancelled;
        }

        var variants = await LockVariantsAsync(order, ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        await inventory.ReleaseAsync(order.Id, ct);
        await debt.UpdateAsync(order, ct);
        return Result.Success;
    }

    /// <summary>Takes the reserved goods out of stock (rule 5.3). The order must be locked.</summary>
    /// <param name="actor">A carrier that says it has them, if nobody of the shop did.</param>
    /// <param name="goneSince">Then the goods have left already, whatever their date says.</param>
    public async Task<Result> TakeOutAsync(Order order, CancellationToken ct, Actor? actor = null, DateTimeOffset? goneSince = null)
    {
        var variants = await LockVariantsAsync(order, ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        if (order.WaitsFor is not null)
        {
            // Before the goods move, because the database keeps the lines of a finished sale as they are.
            order.KnowCosts(id => variants.Value[id] is { HasStock: true } variant ? variant.AverageCost : null);
            await unitOfWork.SaveChangesAsync(ct);
        }

        var issued = await inventory.IssueReservedAsync(order.Id, order.LocationId,
            Ingredients.GoodsOf(order, variants.Value, goneSince), ct, actor);
        if (issued.IsSuccess)
        {
            await inventory.UseIngredientsAsync(order.Id, order.LocationId, Ingredients.Of(order, variants.Value), ct, actor);
        }

        return issued;
    }

    /// <summary>What the customer still has to pay.</summary>
    public async Task<decimal> GetDueAsync(Order order, CancellationToken ct) =>
        Math.Max(0, order.Total - (await payments.GetBalanceAsync(order.Id, ct)).Paid);

    /// <summary>What the customer has to pay before the goods leave.</summary>
    public async Task<decimal> GetDueNowAsync(Order order, CancellationToken ct) => Math.Max(0, await GetDueAsync(order, ct) - (order.Total - order.InAdvance));

    private Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> LockVariantsAsync(Order order, CancellationToken ct) =>
        catalog.LockVariantsAsync(Ingredients.ToLock(order), ct);
}
