using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Assistants;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Assistants.RevokeAiAssistant;

internal sealed class RevokeAiAssistantCommandHandler(
    IAiAssistantRepository assistants, IAuditLog audit, IUnitOfWork unitOfWork, ICurrentActor currentActor, TimeProvider clock)
    : ICommandHandler<RevokeAiAssistantCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RevokeAiAssistantCommand command, CancellationToken ct)
    {
        if (!currentActor.Get().IsHuman)
        {
            return AiAssistantErrors.PeopleOnly;
        }

        if (await assistants.FindAsync(command.Id, ct) is not { } assistant)
        {
            return AiAssistantErrors.NotFound;
        }

        if (assistant.RevokedAt is null)
        {
            assistant.Revoke(clock.GetUtcNow());
            audit.Record(new AuditEvent("ai-assistant.revoked", "AI assistant", assistant.Id.ToString(), $"Disconnected the AI assistant \"{assistant.Name}\""));
            await unitOfWork.SaveChangesAsync(ct);
        }

        return assistant.Id;
    }
}
