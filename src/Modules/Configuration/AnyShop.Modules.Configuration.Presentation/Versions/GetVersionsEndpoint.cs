using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Versions.GetVersions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Versions;

internal sealed class GetVersionsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/configuration/versions", async (
            int? before, IQueryHandler<GetVersionsQuery, IReadOnlyList<VersionSummaryResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetVersionsQuery(before), ct)).ToOk());
}
