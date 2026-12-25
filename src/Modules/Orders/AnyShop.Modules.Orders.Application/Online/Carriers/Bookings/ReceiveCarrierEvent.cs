using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.Carriers.Bookings;

/// <summary>
/// A known carrier says that something changed. It does not sign its messages, so only the code of the parcel counts, and the
/// shop asks the carrier what really happened.
/// </summary>
/// <param name="Message">The fields of the message, whatever format it had.</param>
[Public]
public sealed record ReceiveCarrierEventCommand(Guid CarrierId, IReadOnlyDictionary<string, string> Message) : ICommand<bool>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"carrier:{CarrierId}";
}

internal sealed class ReceiveCarrierEventCommandHandler(IOnlineOrderRepository online, CarrierAccounts accounts, IOutbox outbox, TimeProvider clock) : ICommandHandler<ReceiveCarrierEventCommand, bool>
{
    /// <returns>Whether it was about a parcel of this shop. The sender does not learn that.</returns>
    public async Task<Result<bool>> HandleAsync(ReceiveCarrierEventCommand command, CancellationToken ct)
    {
        if (await online.FindCarrierAsync(command.CarrierId, ct) is not { } link || accounts.Find(link.Provider)?.ReadCode(command.Message) is not { Length: > 0 and <= 100 } code
            || await online.FindBookingAsync(link.Id, code, ct) is not { } booking)
        {
            return false;
        }

        link.Hear(clock.GetUtcNow());
        await outbox.WakeAsync(CarrierWork.Booking, booking.Id, ct);
        return true;
    }
}
