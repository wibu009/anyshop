using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Configuration.Application.Drafts.MoveDraft;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Drafts;

internal sealed class MoveDraftEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/configuration/drafts/{id:guid}/move-to-current", (
            Guid id, RevisionRequest request, ICommandHandler<MoveDraftCommand, Guid> handler,
            IQueryHandler<GetDraftQuery, DraftResponse> drafts, CancellationToken ct) =>
            handler.HandleAsync(new MoveDraftCommand(id, request.Revision), ct).ToDraftAsync(drafts, ct));
}
