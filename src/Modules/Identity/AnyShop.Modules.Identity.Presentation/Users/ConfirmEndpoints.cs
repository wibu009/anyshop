using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Users.Confirm;
using AnyShop.Modules.Identity.Application.Users.StartConfirmation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Users;

internal sealed class ConfirmEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapPost("/auth/confirm/start", async (ICommandHandler<StartConfirmationCommand, PasskeyChallenge> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new StartConfirmationCommand(), ct)).ToOk());
        api.MapPost("/auth/confirm", async (ConfirmCommand command, ICommandHandler<ConfirmCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent());
    }
}
