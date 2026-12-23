using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Application.Online.KeepOrder;

internal sealed class KeepOrderCommandHandler(OnlineDesk desk) : ICommandHandler<KeepOrderCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(KeepOrderCommand command, CancellationToken ct)
    {
        var order = await desk.LockAsync(command.Id, ct);
        if (!order.IsSuccess)
        {
            return order.Error;
        }

        var kept = order.Value.Keep();
        return kept.IsSuccess ? command.Id : kept.Error;
    }
}
