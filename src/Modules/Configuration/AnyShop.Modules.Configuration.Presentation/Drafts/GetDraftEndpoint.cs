using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Drafts;

internal sealed class GetDraftEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/configuration/drafts/{id:guid}", async (
            Guid id, IQueryHandler<GetDraftQuery, DraftResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetDraftQuery(id), ct)).ToOk());
}
