using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Application.Users.GetCurrentUser;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Users;

internal sealed class GetCurrentUserEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/auth/me", async (IQueryHandler<GetCurrentUserQuery, UserResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCurrentUserQuery(), ct)).ToOk());
}
