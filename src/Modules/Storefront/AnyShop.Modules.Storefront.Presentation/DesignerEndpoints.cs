using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Storefront.Application.Designer;
using AnyShop.Modules.Storefront.Application.Wishes.GetAiWork;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Storefront.Presentation;

internal sealed class DesignerEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/ai-employees", async (IQueryHandler<GetDesignersQuery, DesignersResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetDesignersQuery(), ct)).ToOk());
        api.MapPut("/ai-employees/{id:guid}", async (Guid id, SaveRequest body, ICommandHandler<SaveDesignerCommand, DesignersResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new SaveDesignerCommand(id, body.Name, body.Style, body.Provider, body.Address, body.Model, body.Key, body.MostPerDay), ct)).ToOk());
        api.MapPost("/ai-employees/{id:guid}/remove", async (Guid id, ICommandHandler<RemoveDesignerCommand, DesignersResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RemoveDesignerCommand(id), ct)).ToOk());
        api.MapPost("/ai-employees/{id:guid}/pause", async (Guid id, ICommandHandler<PauseDesignerCommand, DesignersResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new PauseDesignerCommand(id), ct)).ToOk());
        api.MapPost("/ai-employees/{id:guid}/call-back", async (Guid id, ICommandHandler<CallDesignerBackCommand, DesignersResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CallDesignerBackCommand(id), ct)).ToOk());
        api.MapGet("/ai-employees/work", async (IQueryHandler<GetAiWorkQuery, IReadOnlyList<AiWorkResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetAiWorkQuery(), ct)).ToOk());
        api.MapPost("/ai-employees/models", async (FindModelsCommand command, ICommandHandler<FindModelsCommand, IReadOnlyList<string>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToOk());
    }

    private sealed record SaveRequest(string? Name, string? Style, string? Provider, string? Address, string? Model, string? Key, int? MostPerDay);
}
