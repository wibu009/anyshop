using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Drafts.CreateDraft;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Drafts;

internal sealed class CreateDraftEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/configuration/drafts", async (
            CreateDraftCommand command, ICommandHandler<CreateDraftCommand, Guid> handler,
            IQueryHandler<GetDraftQuery, DraftResponse> drafts, CancellationToken ct) =>
        {
            var id = await handler.HandleAsync(command, ct);
            return id.IsSuccess
                ? (await drafts.HandleAsync(new GetDraftQuery(id.Value), ct)).ToCreated(d => $"/api/configuration/drafts/{d.Id}")
                : ApiResults.Problem(id.Error);
        });
}
