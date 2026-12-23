using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Configuration.Application.Drafts.PublishDraft;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Drafts;

internal sealed class PublishDraftEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/configuration/drafts/{id:guid}/publish", (
            Guid id, RevisionRequest request, ICommandHandler<PublishDraftCommand, Guid> handler,
            IQueryHandler<GetDraftQuery, DraftResponse> drafts, CancellationToken ct) =>
            handler.HandleAsync(new PublishDraftCommand(id, request.Revision), ct).ToDraftAsync(drafts, ct));
}
