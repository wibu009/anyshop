using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Online.TakeMoney;

/// <summary>The customer brings money to the counter before the goods are handed over, such as a deposit (rule 5.25).</summary>
/// <param name="ExpectedDue">What the cashier saw as still to pay. A repeated request finds another amount, so it takes nothing twice.</param>
[Requires(Permission.ManageOnlineOrders)]
public sealed record TakeMoneyCommand(Guid OrderId, decimal? Amount, decimal? ExpectedDue, Guid? CashShiftId = null, decimal? CashReceived = null, TransferPart? Transfer = null, List<CardPart>? GiftCards = null)
    : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"online:{OrderId}";
}

internal sealed class TakeMoneyCommandHandler(OnlineDesk desk, CounterPayments payments, OrderDebt debt, Currency currency) : ICommandHandler<TakeMoneyCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(TakeMoneyCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        currency.CheckUnitAmount(checks, command.Amount, "amount", "The amount");
        checks.That(command.Amount is null or > 0, "amount", "Enter the amount that the customer pays now.");
        TransferPart.Check(checks, command.Transfer, currency);
        CardPart.Check(checks, command.GiftCards, currency);
        if (checks.Error is { } error)
        {
            return error;
        }

        var locked = await desk.LockOwnAsync(command.OrderId, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var order = locked.Value;
        if (order.Status != OrderStatus.Confirmed || order.FulfillmentStatus != FulfillmentStatus.Unfulfilled)
        {
            return OnlineOrderErrors.Closed;
        }

        // The carrier was told to collect what was open then.
        if (order.IsBooked)
        {
            return OnlineOrderErrors.IsBooked;
        }

        var due = await desk.GetDueAsync(order, ct);
        if (due != command.ExpectedDue)
        {
            return OrderErrors.TotalChanged(due, command.ExpectedDue ?? 0, currency.Code);
        }

        if (command.Amount > due)
        {
            return Error.InvalidField("amount", $"The customer only has to pay {DecimalText.Format(due)}.");
        }

        var balance = await payments.TakeAsync(order, command.Amount!.Value, command.Transfer, command.CashShiftId, command.CashReceived, ct, giftCards: command.GiftCards);
        if (!balance.IsSuccess)
        {
            return balance.Error;
        }

        await debt.UpdateAsync(order, ct);
        return order.Id;
    }
}
