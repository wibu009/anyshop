using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Identity.Application.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Users;

internal sealed class SignOutEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/auth/sign-out", async (IUserSession session) =>
        {
            await session.EndAsync();
            return TypedResults.NoContent();
        }).AllowAnonymous();
}
