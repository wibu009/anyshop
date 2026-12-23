using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Configuration.Application.Drafts;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Configuration.Application.Drafts.UpdateDraft;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Drafts;

internal sealed class UpdateDraftEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPut("/configuration/drafts/{id:guid}", (
            Guid id, Request request, ICommandHandler<UpdateDraftCommand, Guid> handler,
            IQueryHandler<GetDraftQuery, DraftResponse> drafts, CancellationToken ct) =>
            handler.HandleAsync(new UpdateDraftCommand(id, request.Revision, request.Title, request.Changes), ct).ToDraftAsync(drafts, ct));

    private sealed record Request(int Revision, string? Title, List<ChangeInput>? Changes);
}
