using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Versions.GetVersion;
using AnyShop.Modules.Configuration.Application.Versions.RollBack;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Versions;

internal sealed class RollBackEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/configuration/versions/{number:int}/roll-back", async (
            int number, Request request, ICommandHandler<RollBackCommand, int> handler,
            IQueryHandler<GetVersionQuery, VersionResponse> versions, CancellationToken ct) =>
        {
            var published = await handler.HandleAsync(new RollBackCommand(number, request.CurrentVersion), ct);
            return published.IsSuccess
                ? (await versions.HandleAsync(new GetVersionQuery(published.Value), ct)).ToCreated(v => $"/api/configuration/versions/{v.Number}")
                : ApiResults.Problem(published.Error);
        });

    private sealed record Request(int CurrentVersion);
}
