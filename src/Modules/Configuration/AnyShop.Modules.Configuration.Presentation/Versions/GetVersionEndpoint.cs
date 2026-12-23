using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Versions.GetVersion;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Versions;

internal sealed class GetVersionEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/configuration/versions/{number:int}", async (
            int number, IQueryHandler<GetVersionQuery, VersionResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetVersionQuery(number), ct)).ToOk());
}
