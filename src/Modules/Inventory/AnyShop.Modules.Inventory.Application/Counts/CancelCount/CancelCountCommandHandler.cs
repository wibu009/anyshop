using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Domain.Counts;

namespace AnyShop.Modules.Inventory.Application.Counts.CancelCount;

internal sealed class CancelCountCommandHandler(ICountRepository counts, ICurrentAccess access, TimeProvider clock) : ICommandHandler<CancelCountCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CancelCountCommand command, CancellationToken ct)
    {
        if (await counts.LockAsync(command.Id, ct) is not { } count || !access.Get().CanUse(count.LocationId))
        {
            return CountErrors.NotFound;
        }

        if (count.Status == CountStatus.Cancelled)
        {
            return count.Id;
        }

        var finished = count.Finish(CountStatus.Cancelled, clock.GetUtcNow());
        return finished.IsSuccess ? count.Id : finished.Error;
    }
}
