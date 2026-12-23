using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Assistants.RevokeAiAssistant;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Assistants;

internal sealed class RevokeAiAssistantEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/ai-assistants/{id:guid}/revoke", async (
            Guid id, ICommandHandler<RevokeAiAssistantCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RevokeAiAssistantCommand(id), ct)).ToOk());
}
