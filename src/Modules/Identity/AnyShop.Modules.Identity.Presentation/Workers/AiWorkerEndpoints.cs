using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Workers.CloseAiWorker;
using AnyShop.Modules.Identity.Application.Workers.CreateAiWorker;
using AnyShop.Modules.Identity.Application.Workers.GetAiWorkers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Workers;

internal sealed class AiWorkerEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/ai-workers", async (IQueryHandler<GetAiWorkersQuery, AiWorkersResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetAiWorkersQuery(), ct)).ToOk());
        api.MapPost("/ai-workers", async (
            CreateAiWorkerCommand command, ICommandHandler<CreateAiWorkerCommand, NewWorkerKeyResponse> handler, HttpContext context, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return (await handler.HandleAsync(command, ct)).ToCreated(_ => "/api/ai-workers");
        });
        api.MapPost("/ai-workers/{id:guid}/new-key", async (
            Guid id, NewKeyBody body, ICommandHandler<RestartAiWorkerCommand, NewWorkerKeyResponse> handler, HttpContext context, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return (await handler.HandleAsync(new RestartAiWorkerCommand(id, body.DaysValid, body.Limits), ct)).ToOk();
        });
        api.MapPost("/ai-workers/{id:guid}/close", async (Guid id, ICommandHandler<CloseAiWorkerCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CloseAiWorkerCommand(id), ct)).ToNoContent());
    }

    private sealed record NewKeyBody(int? DaysValid, LimitsInput? Limits);
}
