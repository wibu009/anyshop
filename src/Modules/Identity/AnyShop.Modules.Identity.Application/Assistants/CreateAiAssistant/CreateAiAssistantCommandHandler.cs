using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Assistants;

namespace AnyShop.Modules.Identity.Application.Assistants.CreateAiAssistant;

internal sealed class CreateAiAssistantCommandHandler(
    IAiAssistantRepository assistants, SecurityMessages messages, IAuditLog audit, IUnitOfWork unitOfWork, ICurrentActor currentActor, TimeProvider clock)
    : ICommandHandler<CreateAiAssistantCommand, NewAiAssistantResponse>
{
    public async Task<Result<NewAiAssistantResponse>> HandleAsync(CreateAiAssistantCommand command, CancellationToken ct)
    {
        var key = AssistantKeys.Generate();
        var created = AiAssistant.Create(command.Name, command.DaysValid, AssistantKeys.Hash(key), currentActor.Get(), clock.GetUtcNow());
        if (!created.IsSuccess)
        {
            return created.Error;
        }

        var assistant = created.Value;
        assistants.Add(assistant);
        audit.Record(new AuditEvent("ai-assistant.created", "AI assistant", assistant.Id.ToString(), $"Connected the AI assistant \"{assistant.Name}\"")
        {
            After = new { assistant.Name, assistant.ExpiresAt },
        });
        await messages.TellOwnerAsync("A new key for an AI assistant",
            $"The AI assistant \"{assistant.Name}\" got a key for your shop. It can only prepare drafts of the configuration. If you did not do this, "
            + "disconnect it on the page \"AI assistants\", and sign out everywhere else on the page \"My account\".", ct);
        await unitOfWork.SaveChangesAsync(ct);
        return new NewAiAssistantResponse(assistant.Id, assistant.Name, assistant.ExpiresAt, key);
    }
}
