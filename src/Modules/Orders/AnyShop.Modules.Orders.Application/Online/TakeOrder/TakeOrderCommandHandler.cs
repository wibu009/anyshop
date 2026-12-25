using AnyShop.Common.Application;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Online.TakeOrder;

internal sealed class TakeOrderCommandHandler(OrderPlacer placer, ISettings settings, ICurrentActor currentActor) : ICommandHandler<TakeOrderCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(TakeOrderCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var contact = command.Contact!.Read(command.Delivery, checks);
        var reason = checks.OptionalText(command.DiscountReason, "discountReason", "The reason", 200);
        if (command.Discount is not null && reason is null && await settings.GetAsync(OrderSettings.DiscountReasonRequired, ct))
        {
            return PricingErrors.ReasonRequired;
        }

        var tracking = TrackingToken.Hash(command.TrackingToken!);
        var fingerprint = RequestFingerprint.Of(new
        {
            Lines = command.Lines!.OrderBy(l => l.VariantId), command.Delivery, command.Payment, contact, tracking, command.ExpectedTotal, command.Source,
            command.Discount, reason,
        });
        return await placer.PlaceAsync(new OrderRequest(command.Id, command.Lines!, command.Delivery!.Value, command.Payment!.Value, contact, tracking,
            command.ExpectedTotal!.Value, command.ConfirmedRules, fingerprint, currentActor.Get(), command.Source!.Value, new StaffSale(command.Discount), reason), ct);
    }
}
