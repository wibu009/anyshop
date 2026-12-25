using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Making;

namespace AnyShop.Modules.Orders.Application.Making;

/// <summary>What somebody has to make now at a location, the oldest first (rule 5.23).</summary>
[Requires(Permission.MakeOrders, Permission.Sell)]
public sealed record GetToMakeQuery(Guid LocationId) : IQuery<IReadOnlyList<ToMake>>;

internal sealed class GetToMakeQueryHandler(MakingList list, IInventory inventory) : IQueryHandler<GetToMakeQuery, IReadOnlyList<ToMake>>
{
    public async Task<Result<IReadOnlyList<ToMake>>> HandleAsync(GetToMakeQuery query, CancellationToken ct)
    {
        var location = await inventory.CheckLocationAsync(query.LocationId, ct);
        return location.IsSuccess ? Result.From(await list.GetAsync(query.LocationId, onlyId: null, ct)) : location.Error;
    }
}

/// <summary>Everything of a round or an order is made, so nobody sees it any more. Safe to repeat.</summary>
/// <param name="IsMade">False brings it back, for a wrong tap.</param>
[Requires(Permission.MakeOrders, Permission.Sell)]
public sealed record MarkMadeCommand(Guid Id, bool IsMade) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"made:{Id}";
}

internal sealed class MarkMadeCommandHandler(MakingList list, IMadeTicketRepository tickets, ICurrentAccess access, ICurrentActor actor, TimeProvider clock) : ICommandHandler<MarkMadeCommand, Guid>
{
    private static readonly Error NotFound = Error.NotFound("There is nothing to make for this order.");

    public async Task<Result<Guid>> HandleAsync(MarkMadeCommand command, CancellationToken ct)
    {
        if (await tickets.FindAsync(command.Id, ct) is { } made)
        {
            if (!access.Get().CanUse(made.LocationId))
            {
                return NotFound;
            }

            if (!command.IsMade)
            {
                tickets.Remove(made);
            }

            return command.Id;
        }

        if (!command.IsMade)
        {
            return command.Id;
        }

        if ((await list.GetAsync(locationId: null, command.Id, ct)).SingleOrDefault() is not { } open || !access.Get().CanUse(open.LocationId))
        {
            return NotFound;
        }

        tickets.Add(MadeTicket.Create(open.Id, open.LocationId, actor.Get(), clock.GetUtcNow()));
        return command.Id;
    }
}
