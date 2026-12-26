using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.PayBack;

/// <summary>
/// Gives a customer the money at the counter that the shop owes, for example the deposit of a cancelled order (rule 6.6). What
/// a gift card paid goes back to the card, and only the rest leaves the drawer.
/// </summary>
/// <param name="Amount">Everything if it is empty. What came through a payment gateway goes back there (rule 6.6).</param>
/// <param name="ExpectedOwed">What the page showed. A repeated request finds another amount, so nothing is paid twice.</param>
/// <param name="OnlyGiftCards">The customer is not here, so the rest goes back in another way.</param>
[Requires(Permission.TakeReturns)]
[PausedInEmergency]
public sealed record PayBackCommand(Guid OrderId, decimal? Amount, decimal? ExpectedOwed, Guid? CashShiftId = null, bool OnlyGiftCards = false) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"online:{OrderId}";
}

internal sealed class PayBackCommandHandler(OnlineDesk desk, IPayments payments, ITransferRefunds transfers, OrderDebt debt, Currency currency) : ICommandHandler<PayBackCommand, Guid>
{
    private static readonly Error OnItsWay = Error.Conflict("refund_open", "Somebody asked already to pay this back in another way. Reject that first.");

    public async Task<Result<Guid>> HandleAsync(PayBackCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        currency.CheckUnitAmount(checks, command.Amount ?? 0, "amount", "The amount");
        checks.That(command.Amount is null or > 0, "amount", "Enter the amount to pay back.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var locked = await desk.LockAsync(command.OrderId, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var order = locked.Value;
        if (order.Owed == 0 || order.Owed != command.ExpectedOwed)
        {
            return OrderErrors.TotalChanged(order.Owed, command.ExpectedOwed ?? 0, currency.Code);
        }

        if (command.Amount > order.Owed)
        {
            return Error.InvalidField("amount", $"The shop only owes {DecimalText.Format(order.Owed)}.");
        }

        if ((await transfers.GetAsync(order.Id, ct)).Any(r => r.Status == "Waiting"))
        {
            return OnItsWay;
        }

        var paid = await payments.RefundAsync(new ReturnRefund(order.Id, ReturnId: null, order.LocationId, command.CashShiftId, command.Amount ?? order.Owed, OnlyGiftCards: command.OnlyGiftCards), ct);
        if (!paid.IsSuccess)
        {
            return paid.Error;
        }

        await debt.UpdateAsync(order, ct);
        return order.Id;
    }
}
