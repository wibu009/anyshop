using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Passkeys.AddPasskey;
using AnyShop.Modules.Identity.Application.Passkeys.GetPasskeys;
using AnyShop.Modules.Identity.Application.Passkeys.RemovePasskey;
using AnyShop.Modules.Identity.Application.Passkeys.StartAddingPasskey;
using AnyShop.Modules.Identity.Application.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Passkeys;

internal sealed class PasskeyEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/auth/passkeys", async (IQueryHandler<GetPasskeysQuery, IReadOnlyList<PasskeyResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPasskeysQuery(), ct)).ToOk());
        api.MapPost("/auth/passkeys/start", async (ICommandHandler<StartAddingPasskeyCommand, PasskeyChallenge> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new StartAddingPasskeyCommand(), ct)).ToOk());
        api.MapPost("/auth/passkeys", async (
            AddPasskeyCommand command, ICommandHandler<AddPasskeyCommand, ChangeOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToOk());
        api.MapPost("/auth/passkeys/{id:guid}/remove", async (
            Guid id, ICommandHandler<RemovePasskeyCommand, ChangeOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RemovePasskeyCommand(id), ct)).ToOk());
    }
}
