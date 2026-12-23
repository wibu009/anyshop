using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Assistants.GetAiAssistants;

public sealed record GetAiAssistantsQuery : IQuery<IReadOnlyList<AiAssistantResponse>>;
