using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Drafts.GetDrafts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Drafts;

internal sealed class GetDraftsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/configuration/drafts", async (
            bool isOpen, Guid? before, IQueryHandler<GetDraftsQuery, IReadOnlyList<DraftSummaryResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetDraftsQuery(isOpen, before), ct)).ToOk());
}
