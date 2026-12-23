using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Security;

namespace AnyShop.Modules.Identity.Application.Security.CancelChangeByLink;

internal sealed class CancelChangeByLinkCommandHandler(SensitiveChanges changes, ISecurityRepository security)
    : ICommandHandler<CancelChangeByLinkCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CancelChangeByLinkCommand command, CancellationToken ct) =>
        await security.FindChangeByTokenAsync(CancelTokens.Hash(command.Token ?? ""), ct) is { } id
            ? await changes.CancelAsync(id, Actor.System, ct)
            : SecurityErrors.ChangeNotFound;
}
