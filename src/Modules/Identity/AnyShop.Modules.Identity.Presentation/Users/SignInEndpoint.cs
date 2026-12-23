using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Application.Users.SignIn;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Users;

internal sealed class SignInEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/auth/sign-in", async (
            SignInCommand command, ICommandHandler<SignInCommand, UserResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToOk())
            .AllowAnonymous();
}
