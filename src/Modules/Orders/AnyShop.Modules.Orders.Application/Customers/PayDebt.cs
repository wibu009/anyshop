using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Customers;

/// <summary>A customer pays for goods that they took earlier. The oldest orders are paid first.</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="LocationId">Where the money comes in. It does not have to be where the goods were sold.</param>
/// <param name="Transfer">What the customer sent to the bank account instead of paying cash.</param>
[Requires(Permission.Sell)]
public sealed record PayDebtCommand(Guid Id, Guid CustomerId, Guid LocationId, decimal? Amount, Guid? CashShiftId = null, TransferPart? Transfer = null) : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"customer-payment:{Id}";
}

internal sealed class PayDebtCommandHandler(
    ICustomerRepository customers, IOrderRepository orders, IInventory inventory, CounterPayments payments, OrderDebt debt, ICurrentActor currentActor, Currency currency, TimeProvider clock)
    : ICommandHandler<PayDebtCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(PayDebtCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        currency.CheckUnitAmount(checks, command.Amount, "amount", "The amount");
        checks.That(command.Amount != 0, "amount", "The amount must be more than zero.");
        TransferPart.Check(checks, command.Transfer, currency);
        checks.That(command.Transfer is null || command.Transfer.Amount <= command.Amount, "transfer", "The transfer cannot be more than the amount.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var fingerprint = RequestFingerprint.Of(new { command.CustomerId, command.LocationId, command.Amount, command.CashShiftId, command.Transfer });
        if (await customers.FindPaymentAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        if (await customers.LockAsync(command.CustomerId, ct) is not { } customer)
        {
            return CustomerErrors.Unknown;
        }

        var amount = command.Amount!.Value;
        var parts = new List<(Order Order, decimal Part)>();
        var left = amount;
        // All orders before the first money: whoever takes goods back also locks the order first and the cash shift then.
        foreach (var orderId in await customers.GetUnpaidOrdersAsync(customer.Id, ct))
        {
            // Goods may have come back while this waited for the order.
            var order = (await orders.LockAsync(orderId, ct))!;
            var part = Math.Min(left, order.Due);
            if (part > 0)
            {
                parts.Add((order, part));
                left -= part;
            }

            if (left == 0)
            {
                break;
            }
        }

        if (left > 0)
        {
            return CustomerErrors.TooMuch(amount - left);
        }

        var transferred = command.Transfer?.Amount ?? 0;
        foreach (var (order, part) in parts)
        {
            var byTransfer = Math.Min(part, transferred);
            var paid = await payments.TakeAsync(order, part, byTransfer > 0 ? command.Transfer! with { Amount = byTransfer } : null, command.CashShiftId, cashReceived: null, ct, locationId: command.LocationId);
            if (!paid.IsSuccess)
            {
                return paid.Error;
            }

            await debt.UpdateAsync(order, ct);
            transferred -= byTransfer;
        }

        customers.Add(CustomerPayment.Create(command.Id, customer.Id, command.LocationId, amount, currentActor.Get(), fingerprint, clock.GetUtcNow()));
        return SaveOutcome.Created;
    }
}
