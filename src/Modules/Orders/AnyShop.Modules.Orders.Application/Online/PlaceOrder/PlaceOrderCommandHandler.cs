using AnyShop.Modules.Orders.Application.Accounts;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Application.Online.PlaceOrder;

internal sealed class PlaceOrderCommandHandler(OrderPlacer placer, AccountDesk accounts) : ICommandHandler<PlaceOrderCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(PlaceOrderCommand command, CancellationToken ct)
    {
        var contact = command.Contact!.Read(command.Delivery, new InputChecks());
        var tracking = TrackingToken.Hash(command.TrackingToken!);
        var fingerprint = RequestFingerprint.Of(new
        {
            Lines = CartLine.Sort(command.Lines!), command.Delivery, command.Payment, contact, tracking, command.ExpectedTotal, command.Code, command.Deposit, command.WaitsFor,
        });
        return await placer.PlaceAsync(new OrderRequest(command.Id, command.Lines!, command.Delivery!.Value, command.Payment!.Value, contact, command.TrackingToken!,
            command.ExpectedTotal!.Value, command.ConfirmedRules, fingerprint, Actor.Customer, Code: command.Code, Visitor: command.Visitor, Deposit: command.Deposit, WaitsFor: command.WaitsFor, AccountId: await accounts.FindIdAsync(ct)), ct);
    }
}
