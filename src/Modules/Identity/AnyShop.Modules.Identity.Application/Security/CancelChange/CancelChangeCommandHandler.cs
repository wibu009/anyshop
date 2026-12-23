using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Application.Security.CancelChange;

internal sealed class CancelChangeCommandHandler(SensitiveChanges changes, ICurrentAccess access) : ICommandHandler<CancelChangeCommand, Guid>
{
    public Task<Result<Guid>> HandleAsync(CancelChangeCommand command, CancellationToken ct) =>
        changes.CancelAsync(command.Id, access.Get().Actor, ct);
}
