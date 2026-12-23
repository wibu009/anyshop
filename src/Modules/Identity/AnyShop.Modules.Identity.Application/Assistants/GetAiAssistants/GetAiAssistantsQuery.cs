using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Assistants.GetAiAssistants;

[OwnerOnly]
public sealed record GetAiAssistantsQuery : IQuery<IReadOnlyList<AiAssistantResponse>>;
