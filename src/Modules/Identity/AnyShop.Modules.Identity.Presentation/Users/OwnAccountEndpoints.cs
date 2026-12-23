using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Users.ChangePassword;
using AnyShop.Modules.Identity.Application.Users.EndOtherSessions;
using Microsoft.AspNetCore.Builder;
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
    }
}
