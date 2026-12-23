using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Configuration.Application.Drafts.DiscardDraft;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Drafts;

internal sealed class DiscardDraftEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/configuration/drafts/{id:guid}/discard", (
            Guid id, RevisionRequest request, ICommandHandler<DiscardDraftCommand, Guid> handler,
            IQueryHandler<GetDraftQuery, DraftResponse> drafts, CancellationToken ct) =>
            handler.HandleAsync(new DiscardDraftCommand(id, request.Revision), ct).ToDraftAsync(drafts, ct));
}
