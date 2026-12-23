using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Assistants.RevokeAiAssistant;

[OwnerOnly]
public sealed record RevokeAiAssistantCommand(Guid Id) : ICommand<Guid>;
