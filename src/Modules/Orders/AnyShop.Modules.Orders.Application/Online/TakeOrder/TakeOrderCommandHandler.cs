using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Application.Online.TakeOrder;

internal sealed class TakeOrderCommandHandler(OrderPlacer placer, ICurrentActor currentActor) : ICommandHandler<TakeOrderCommand, SaveOutcome>
{
    public Task<Result<SaveOutcome>> HandleAsync(TakeOrderCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var contact = command.Contact!.Read(command.Delivery, checks);
        var reason = checks.OptionalText(command.DiscountReason, "discountReason", "The reason", 200);
        var tracking = TrackingToken.Hash(command.TrackingToken!);
        var fingerprint = RequestFingerprint.Of(new
        {
            Lines = CartLine.Sort(command.Lines!), command.Delivery, command.Payment, contact, tracking, command.ExpectedTotal, command.Source,
            command.Discount, reason, command.Code, command.Deposit, command.WaitsFor,
        });
        return placer.PlaceAsync(new OrderRequest(command.Id, command.Lines!, command.Delivery!.Value, command.Payment!.Value, contact, command.TrackingToken!,
            command.ExpectedTotal!.Value, command.ConfirmedRules, fingerprint, currentActor.Get(), command.Source!.Value, new StaffSale(command.Discount, OrderContact.KeyOf(contact.Phone)), reason, command.Code, Deposit: command.Deposit, WaitsFor: command.WaitsFor), ct);
    }
}
