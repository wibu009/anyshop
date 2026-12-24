using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Reorder;

namespace AnyShop.Modules.Inventory.Application.Reorder.DecideSuggestion;

internal sealed class DecideSuggestionCommandHandler(IReorderRepository suggestions, IInventory inventory, ICurrentAccess currentAccess, TimeProvider clock)
    : ICommandHandler<DecideSuggestionCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DecideSuggestionCommand command, CancellationToken ct)
    {
        var access = currentAccess.Get();
        if (!access.Actor.IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        if (await suggestions.FindAsync(command.Id, ct) is not { } suggestion || !access.CanUse(suggestion.LocationId))
        {
            return ReorderErrors.NotFound;
        }

        if (command.IsAccepted && await inventory.CheckLocationAsync(suggestion.LocationId, ct) is { IsSuccess: false } closed)
        {
            return closed.Error;
        }

        var decided = suggestion.Decide(command.IsAccepted, access.Actor, clock.GetUtcNow());
        return decided.IsSuccess ? suggestion.Id : decided.Error;
    }
}
