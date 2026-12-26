using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.PayOnline;

internal sealed class PayOnlineCommandHandler(
    IReadDb db, IOrderRepository orders, OnlineDesk desk, IGatewayPayments gateway, IUnitOfWork unitOfWork, WebLinks links, TimeProvider clock)
    : ICommandHandler<PayOnlineCommand, Uri>
{
    /// <summary>One try. After that, the customer can start again as long as the order waits.</summary>
    private static readonly TimeSpan TimeForOneTry = TimeSpan.FromMinutes(15);

    /// <summary>The shop asks the gateway about each one, so nobody can start any number of them.</summary>
    private const int MostOpenTries = 5;

    public async Task<Result<Uri>> HandleAsync(PayOnlineCommand command, CancellationToken ct)
    {
        if (await TrackedOrders.FindIdAsync(db, command.Token, ct) is not { } orderId)
        {
            return WebShopErrors.TrackingNotFound;
        }

        var number = "";
        var started = await unitOfWork.InTransactionAsync($"pay:{orderId}", async () =>
        {
            var order = (await orders.LockAsync(orderId, ct))!;
            number = order.Number;
            var (now, due) = (clock.GetUtcNow(), await desk.GetDueNowAsync(order, ct));
            if (order.Status != OrderStatus.Confirmed || order.PaymentChoice != PaymentChoice.Online || due == 0)
            {
                return order.Status == OrderStatus.Cancelled ? WebShopErrors.PayingTimeOver : WebShopErrors.NothingToPay;
            }

            if ((await gateway.GetOpenAsync(order.Id, ct)).Count >= MostOpenTries || (await gateway.GetHeldOrdersAsync(ct)).Contains(order.Id))
            {
                return WebShopErrors.PaymentIsChecked;
            }

            // The gateway must not take money after the order has ended.
            var until = order.PayBefore is { } last && last < now + TimeForOneTry ? last : now + TimeForOneTry;
            return until <= now.AddMinutes(1) ? WebShopErrors.PayingTimeOver : await gateway.StartAsync(order.Id, due, until, ct);
        }, ct);

        // Outside the transaction, because a gateway can take long to answer.
        return started.IsSuccess
            ? await gateway.OpenAsync(started.Value, $"Order {number.Replace("-", "")}", links.PaidOrder(number), command.Ip, ct)
            : started.Error;
    }
}

internal sealed class CheckPaymentCommandHandler(IReadDb db, OnlinePayments payments) : ICommandHandler<CheckPaymentCommand, string>
{
    public async Task<Result<string>> HandleAsync(CheckPaymentCommand command, CancellationToken ct)
    {
        if (await TrackedOrders.FindIdAsync(db, command.Token, ct) is not { } orderId)
        {
            return WebShopErrors.TrackingNotFound;
        }

        await payments.CheckAsync(orderId, ct);
        return "";
    }
}
