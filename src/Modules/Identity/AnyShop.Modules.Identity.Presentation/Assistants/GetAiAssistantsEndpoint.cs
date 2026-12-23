using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Assistants;
using AnyShop.Modules.Identity.Application.Assistants.GetAiAssistants;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Assistants;

internal sealed class GetAiAssistantsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/ai-assistants", async (
            IQueryHandler<GetAiAssistantsQuery, IReadOnlyList<AiAssistantResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetAiAssistantsQuery(), ct)).ToOk());
}
