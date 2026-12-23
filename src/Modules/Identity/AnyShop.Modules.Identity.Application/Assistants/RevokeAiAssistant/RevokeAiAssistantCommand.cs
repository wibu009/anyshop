using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Assistants.RevokeAiAssistant;

public sealed record RevokeAiAssistantCommand(Guid Id) : ICommand<Guid>;
