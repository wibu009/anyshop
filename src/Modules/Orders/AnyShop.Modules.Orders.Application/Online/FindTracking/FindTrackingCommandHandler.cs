using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.FindTracking;

internal sealed class FindTrackingCommandHandler(IReadDb db, IOrderRepository orders, PhoneGuesses guesses) : ICommandHandler<FindTrackingCommand, string>
{
    public async Task<Result<string>> HandleAsync(FindTrackingCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var number = checks.Text(command.Number, "number", "The order number", 20).ToUpperInvariant();
        var phone = OrderContact.KeyOf(checks.Text(command.Phone, "phone", "The phone number", 20));
        checks.That(TrackingToken.IsValid(command.TrackingToken), "trackingToken", "The secret for the link needs 32 random bytes.");
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!await guesses.MayTryAsync(phone, ct))
        {
            return WebShopErrors.TooManyGuesses;
        }

        var id = await db.Query<Order>().Where(o => o.Number == number
                && db.Query<OrderContact>().Any(c => c.OrderId == o.Id && c.PhoneKey == phone && c.PhoneKey != ""))
            .Select(o => (Guid?)o.Id).SingleOrDefaultAsync(ct);
        if (id is null || await orders.LockAsync(id.Value, ct) is not { } order)
        {
            return WebShopErrors.TrackingNotFound;
        }

        order.AllowFinding(TrackingToken.Hash(command.TrackingToken!));
        return order.Number;
    }
}
