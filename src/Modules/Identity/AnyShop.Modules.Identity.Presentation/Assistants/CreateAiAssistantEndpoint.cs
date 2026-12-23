using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Assistants.CreateAiAssistant;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Assistants;

internal sealed class CreateAiAssistantEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/ai-assistants", async (
            CreateAiAssistantCommand command, ICommandHandler<CreateAiAssistantCommand, NewAiAssistantResponse> handler,
            HttpContext context, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return (await handler.HandleAsync(command, ct)).ToCreated(_ => "/api/ai-assistants");
        });
}
