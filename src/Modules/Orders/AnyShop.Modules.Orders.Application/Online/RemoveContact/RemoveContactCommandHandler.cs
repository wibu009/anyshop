using AnyShop.Modules.Orders.Domain.Reviews;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Tabs;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.RemoveContact;

internal sealed class RemoveContactCommandHandler(ContactRemover remover) : ICommandHandler<RemoveContactCommand, Guid>
{
    public Task<Result<Guid>> HandleAsync(RemoveContactCommand command, CancellationToken ct) => remover.RemoveAsync(command.OrderId, ct);
}

/// <summary>Removes what an order says about its customer.</summary>
internal sealed class ContactRemover(OnlineDesk desk, IOnlineOrderRepository online, ITransferRefunds refunds, ITabRepository tabs, IReviewRepository reviews, IInvoices invoices, IAuditLog audit, TimeProvider clock)
{
    private static readonly Error StillOpen = Error.Conflict("order_open", "This order is still open, so the shop needs the details. Finish or cancel it first.");

    private static readonly Error TableStillOpen = Error.Conflict("tab_open", "The table of this order has not paid everything yet, so the counter needs its notes. Try again after that.");

    private static readonly Error StillOwed = Error.Conflict("refund_open", "The shop still owes this customer money, so it needs the details. Pay it back first.");

    private static readonly Error InvoiceStillOpen = Error.Conflict("invoice_open", "An invoice with the name of this customer is not issued yet. Wait for it, repair it or give it up first.");

    public async Task<Result<Guid>> RemoveAsync(Guid orderId, CancellationToken ct)
    {
        var order = await desk.LockAnyAsync(orderId, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        if (order.Value.Status == OrderStatus.Confirmed)
        {
            return StillOpen;
        }

        if (order.Value.Owed > 0 || (await refunds.GetAsync(orderId, ct)).Any(r => r.Status == "Waiting"))
        {
            return StillOwed;
        }

        var tab = order.Value.TabId is { } tabId ? await tabs.LockAsync(tabId, ct) : null;
        if (tab is { ClosedAt: null })
        {
            return TableStillOpen;
        }

        if (await invoices.NeedsBuyerAsync(orderId, ct))
        {
            return InvoiceStillOpen;
        }

        // A counter sale has none, but maybe the bank account of a refund.
        (await online.FindContactAsync(orderId, ct))?.Remove(clock.GetUtcNow());
        foreach (var shipment in await online.GetShipmentsAsync(orderId, ct))
        {
            shipment.Forget();
        }

        foreach (var booking in await online.GetBookingsAsync(orderId, ct))
        {
            booking.Forget();
        }

        foreach (var step in await online.GetStepsAsync(orderId, ct))
        {
            step.Forget();
        }

        foreach (var review in await reviews.LockOfOrderAsync(orderId, ct))
        {
            review.Forget();
        }

        order.Value.ForgetReasons();
        order.Value.BelongTo(null);
        tab?.Forget();

        await refunds.ForgetCustomerAsync(orderId, ct);
        audit.Record(new AuditEvent("contact.removed", "Order", orderId.ToString(), $"Removed the personal details of order {order.Value.Number}"));
        return orderId;
    }
}
