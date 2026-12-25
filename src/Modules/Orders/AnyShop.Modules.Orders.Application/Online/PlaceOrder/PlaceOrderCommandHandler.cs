using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Application.Online.PlaceOrder;

internal sealed class PlaceOrderCommandHandler(OrderPlacer placer) : ICommandHandler<PlaceOrderCommand, SaveOutcome>
{
    public Task<Result<SaveOutcome>> HandleAsync(PlaceOrderCommand command, CancellationToken ct)
    {
        var contact = command.Contact!.Read(command.Delivery, new InputChecks());
        var tracking = TrackingToken.Hash(command.TrackingToken!);
        var fingerprint = RequestFingerprint.Of(new
        {
            Lines = command.Lines!.OrderBy(l => l.VariantId), command.Delivery, command.Payment, contact, tracking, command.ExpectedTotal, command.Code,
        });
        return placer.PlaceAsync(new OrderRequest(command.Id, command.Lines!, command.Delivery!.Value, command.Payment!.Value, contact, command.TrackingToken!,
            command.ExpectedTotal!.Value, command.ConfirmedRules, fingerprint, Actor.Customer, Code: command.Code, Visitor: command.Visitor), ct);
    }
}
