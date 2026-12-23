using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Counts;
using AnyShop.Modules.Inventory.Application.Counts.CancelCount;
using AnyShop.Modules.Inventory.Application.Counts.EnterCounts;
using AnyShop.Modules.Inventory.Application.Counts.GetCount;
using AnyShop.Modules.Inventory.Application.Counts.PostCount;
using AnyShop.Modules.Inventory.Application.Counts.StartCount;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Counts;

/// <summary>Every change to a stock count answers with the whole count.</summary>
internal sealed class ChangeCountEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapPost("/stock-counts", (
            StartCountCommand command, ICommandHandler<StartCountCommand, Guid> handler,
            IQueryHandler<GetCountQuery, CountResponse> counts, CancellationToken ct) => RunAsync(command, handler, counts, ct));
        api.MapPut("/stock-counts/{id:guid}/lines", (
            Guid id, LinesRequest request, ICommandHandler<EnterCountsCommand, Guid> handler,
            IQueryHandler<GetCountQuery, CountResponse> counts, CancellationToken ct) =>
            RunAsync(new EnterCountsCommand(id, request.Lines), handler, counts, ct));
        api.MapPost("/stock-counts/{id:guid}/post", (
            Guid id, ICommandHandler<PostCountCommand, Guid> handler, IQueryHandler<GetCountQuery, CountResponse> counts, CancellationToken ct) =>
            RunAsync(new PostCountCommand(id), handler, counts, ct));
        api.MapPost("/stock-counts/{id:guid}/cancel", (
            Guid id, ICommandHandler<CancelCountCommand, Guid> handler, IQueryHandler<GetCountQuery, CountResponse> counts, CancellationToken ct) =>
            RunAsync(new CancelCountCommand(id), handler, counts, ct));
    }

    private sealed record LinesRequest(List<CountedLine>? Lines);

    private static async Task<IResult> RunAsync<TCommand>(
        TCommand command, ICommandHandler<TCommand, Guid> handler, IQueryHandler<GetCountQuery, CountResponse> counts, CancellationToken ct)
        where TCommand : ICommand<Guid>
    {
        var changed = await handler.HandleAsync(command, ct);
        return changed.IsSuccess ? (await counts.HandleAsync(new GetCountQuery(changed.Value), ct)).ToOk() : changed.ToOk();
    }
}
