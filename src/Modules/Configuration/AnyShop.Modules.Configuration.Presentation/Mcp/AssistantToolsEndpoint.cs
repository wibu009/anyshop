using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Assistants.GetAssistantTools;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Mcp;

internal sealed class AssistantToolsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/configuration/assistant-tools", async (IQueryHandler<GetAssistantToolsQuery, IReadOnlyList<AssistantToolResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetAssistantToolsQuery(), ct)).ToOk());
}
