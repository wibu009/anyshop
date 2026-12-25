using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Authenticators.AddAuthenticator;
using AnyShop.Modules.Identity.Application.Authenticators.RemoveAuthenticator;
using AnyShop.Modules.Identity.Application.Authenticators.StartAuthenticator;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Sessions.EndSession;
using AnyShop.Modules.Identity.Application.Sessions.GetSessions;
using AnyShop.Modules.Identity.Application.Users.ChangePassword;
using AnyShop.Modules.Identity.Application.Users.EndOtherSessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Users;

/// <summary>What everyone can do with their own account.</summary>
internal sealed class OwnAccountEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapPut("/auth/password", async (
            ChangePasswordCommand command, ICommandHandler<ChangePasswordCommand, ChangeOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToOk());
        api.MapPost("/auth/end-other-sessions", async (ICommandHandler<EndOtherSessionsCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new EndOtherSessionsCommand(), ct)).ToNoContent());
        api.MapGet("/auth/sessions", async (IQueryHandler<GetSessionsQuery, IReadOnlyList<SessionResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSessionsQuery(), ct)).ToOk());
        api.MapPost("/auth/sessions/{id:guid}/end", async (Guid id, ICommandHandler<EndSessionCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new EndSessionCommand(id), ct)).ToNoContent());
        api.MapPost("/auth/authenticator/start", async (
            HttpContext context, ICommandHandler<StartAuthenticatorCommand, AuthenticatorSetup> handler, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return (await handler.HandleAsync(new StartAuthenticatorCommand(), ct)).ToOk();
        });
        api.MapPost("/auth/authenticator", async (
            HttpContext context, AddAuthenticatorCommand command, ICommandHandler<AddAuthenticatorCommand, AddedAuthenticator> handler, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return (await handler.HandleAsync(command, ct)).ToOk();
        });
        api.MapPost("/auth/authenticator/remove", async (ICommandHandler<RemoveAuthenticatorCommand, ChangeOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RemoveAuthenticatorCommand(), ct)).ToOk());
    }
}
