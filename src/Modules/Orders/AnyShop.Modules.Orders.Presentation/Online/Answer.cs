using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.AspNetCore.Http;

namespace AnyShop.Modules.Orders.Presentation.Online;

/// <summary>Runs a command that changes an order and answers with that order.</summary>
public sealed class Answer<TCommand>(ICommandHandler<TCommand, Guid> handler, IQueryHandler<GetOrderQuery, OrderResponse> orders)
    where TCommand : ICommand<Guid>
{
    public async Task<IResult> AfterAsync(TCommand command, CancellationToken ct)
    {
        var changed = await handler.HandleAsync(command, ct);
        return changed.IsSuccess ? (await orders.HandleAsync(new GetOrderQuery(changed.Value), ct)).ToOk() : changed.ToOk();
    }
}
