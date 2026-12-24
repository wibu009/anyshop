using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Domain.Reorder;

namespace AnyShop.Modules.Inventory.Application.Reorder.MarkOrdered;

internal sealed class MarkOrderedCommandHandler(IReorderRepository suggestions, ICurrentAccess currentAccess, TimeProvider clock)
    : ICommandHandler<MarkOrderedCommand, int>
{
    private const int Most = 1000;

    public async Task<Result<int>> HandleAsync(MarkOrderedCommand command, CancellationToken ct)
    {
        var access = currentAccess.Get();
        if (!access.Actor.IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        var ids = (command.Ids ?? []).Distinct().ToList();
        if (ids.Count is 0 or > Most)
        {
            return Error.InvalidField("ids", $"Choose 1 to {Most} products.");
        }

        var chosen = await suggestions.GetAsync(ids, ct);
        if (chosen.Count != ids.Count || chosen.Any(s => !access.CanUse(s.LocationId)))
        {
            return ReorderErrors.NotFound;
        }

        foreach (var suggestion in chosen)
        {
            var ordered = suggestion.Order(clock.GetUtcNow());
            if (!ordered.IsSuccess)
            {
                return ordered.Error;
            }
        }

        return chosen.Count;
    }
}
