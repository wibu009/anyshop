namespace AnyShop.Modules.Identity.Application.Assistants;

public sealed record AiAssistantResponse(
    Guid Id, string Name, string Responsible, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt);
