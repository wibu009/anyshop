using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Configuration.Application.Drafts.ApproveDraft;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Drafts;

internal sealed class ApproveDraftEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/configuration/drafts/{id:guid}/approve", (
            Guid id, RevisionRequest request, ICommandHandler<ApproveDraftCommand, Guid> handler,
            IQueryHandler<GetDraftQuery, DraftResponse> drafts, CancellationToken ct) =>
            handler.HandleAsync(new ApproveDraftCommand(id, request.Revision), ct).ToDraftAsync(drafts, ct));
}
