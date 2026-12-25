using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Assistants.CreateAiAssistant;

[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record CreateAiAssistantCommand(string? Name, int? DaysValid) : ICommand<NewAiAssistantResponse>;

/// <param name="Key">Shown this one time. Only its hash is stored, so nobody can look it up again.</param>
public sealed record NewAiAssistantResponse(Guid Id, string Name, DateTimeOffset ExpiresAt, string Key)
{
    public override string ToString() => $"{nameof(NewAiAssistantResponse)} {Id}";
}
