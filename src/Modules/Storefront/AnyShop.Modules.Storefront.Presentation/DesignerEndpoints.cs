using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Storefront.Application.Designer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Storefront.Presentation;

internal sealed class DesignerEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/ai-designer", async (IQueryHandler<GetDesignerQuery, DesignerResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetDesignerQuery(), ct)).ToOk());
        api.MapPut("/ai-designer", async (SetUpDesignerCommand command, ICommandHandler<SetUpDesignerCommand, DesignerResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToOk());
        api.MapPost("/ai-designer/remove", async (ICommandHandler<RemoveDesignerCommand, DesignerResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RemoveDesignerCommand(), ct)).ToOk());
    }
}
