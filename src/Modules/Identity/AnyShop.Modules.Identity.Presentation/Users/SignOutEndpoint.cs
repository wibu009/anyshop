using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Sessions.SignOut;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Users;

internal sealed class SignOutEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/auth/sign-out", async (ICommandHandler<SignOutCommand, bool> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new SignOutCommand(), ct)).ToNoContent()).AllowAnonymous();
}
