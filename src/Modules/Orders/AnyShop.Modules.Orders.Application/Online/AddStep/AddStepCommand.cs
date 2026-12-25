using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.Online.SendOrder;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Online.AddStep;

/// <summary>Tells the customer how far the goods are.</summary>
/// <param name="Id">Chosen by the client, so repeating it changes nothing.</param>
/// <param name="ArriveUntil">The new date, if the goods come later or earlier than expected.</param>
[Requires(Permission.ManageOnlineOrders)]
public sealed record AddStepCommand(Guid Id, Guid OrderId, DeliveryStepKind? Kind, string? Place, string? Note, DateOnly? ArriveUntil) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"step:{Id}";
}

internal sealed class AddStepCommandHandler(OnlineDesk desk, IOnlineOrderRepository online, DeliveryDates dates, ICurrentAccess access, TimeProvider clock)
    : ICommandHandler<AddStepCommand, Guid>
{
    private static readonly DeliveryStepKind[] ByHand = [DeliveryStepKind.Packed, DeliveryStepKind.AtPlace, DeliveryStepKind.OutForDelivery, DeliveryStepKind.Delayed];

    public async Task<Result<Guid>> HandleAsync(AddStepCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        checks.That(command.Kind is { } chosen && ByHand.Contains(chosen), "kind", "Say what happened.");
        var place = command.Kind == DeliveryStepKind.AtPlace ? checks.Text(command.Place, "place", "The place", 100) : checks.OptionalText(command.Place, "place", "The place", 100);
        var note = checks.OptionalText(command.Note, "note", "The note", 200);
        var today = await dates.GetTodayAsync(ct);
        checks.That(command.Kind != DeliveryStepKind.Delayed || command.ArriveUntil is not null, "arriveUntil", "Give the customer a new date.");
        checks.That(command.ArriveUntil is null || (command.ArriveUntil >= today && command.ArriveUntil <= today.AddDays(SendOrderCommandHandler.MostDays)), "arriveUntil",
            "Choose a day from today on, at most 90 days ahead.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var locked = await desk.LockAsync(command.OrderId, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        if (await online.FindStepAsync(command.Id, ct) is { } existing)
        {
            return (existing.OrderId, existing.Kind) == (command.OrderId, command.Kind) ? command.OrderId : RequestFingerprint.Reused;
        }

        var order = locked.Value;
        if (order.Status != OrderStatus.Confirmed)
        {
            return OnlineOrderErrors.Closed;
        }

        if (command.Kind == DeliveryStepKind.Packed && order.FulfillmentStatus != FulfillmentStatus.Unfulfilled)
        {
            return OnlineOrderErrors.HandedOver;
        }

        if (command.Kind is DeliveryStepKind.AtPlace or DeliveryStepKind.OutForDelivery && !order.IsOnTheWay)
        {
            return OnlineOrderErrors.NotOnTheWay;
        }

        if (command.ArriveUntil is { } day)
        {
            order.Expect(day, day);
        }

        if (command.Kind == DeliveryStepKind.Packed && order.Delivery == DeliveryMethod.Pickup)
        {
            order.Tell(OrderNews.ReadyForPickup);
        }

        online.Add(DeliveryStep.Create(command.Id, order.Id, command.Kind!.Value, place is { Length: > 0 } ? place : null, note, access.Get().Actor, clock.GetUtcNow()));
        return order.Id;
    }
}
