using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Users.FinishPasskeySignIn;
using AnyShop.Modules.Identity.Application.Users.StartPasskeySignIn;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Users;

internal sealed class PasskeySignInEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapPost("/auth/sign-in/passkey/start", async (
            ICommandHandler<StartPasskeySignInCommand, PasskeyChallenge> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new StartPasskeySignInCommand(), ct)).ToOk())
            .AllowAnonymous().RequireRateLimiting(RateLimits.SignIn);
        api.MapPost("/auth/sign-in/passkey/finish", async (
            FinishPasskeySignInCommand command, ICommandHandler<FinishPasskeySignInCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent())
            .AllowAnonymous().RequireRateLimiting(RateLimits.SignIn);
    }
}
