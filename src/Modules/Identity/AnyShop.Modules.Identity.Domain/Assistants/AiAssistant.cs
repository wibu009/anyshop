using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Assistants;

/// <summary>
/// An AI assistant that connects with its own key. It is never the owner: it acts for the person who is
/// responsible for it, and every record says so.
/// </summary>
public sealed class AiAssistant
{
    public const int MaxDaysValid = 90;

    private AiAssistant()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public Guid ResponsibleUserId { get; private set; }

    /// <summary>The key itself is shown once and never stored.</summary>
    public string KeyHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public static Result<AiAssistant> Create(string? name, int? daysValid, string keyHash, Actor creator, DateTimeOffset now)
    {
        if (!creator.IsHuman)
        {
            return AiAssistantErrors.PeopleOnly;
        }

        var checks = new InputChecks();
        var assistantName = checks.Text(name, "name", "Name", 100);
        checks.That(daysValid is >= 1 and <= MaxDaysValid, "daysValid", $"A key can be valid for 1 to {MaxDaysValid} days.");
        return checks.Error is { } error
            ? error
            : new AiAssistant
            {
                Id = Guid.CreateVersion7(), Name = assistantName, ResponsibleUserId = creator.Id, KeyHash = keyHash,
                CreatedAt = now, ExpiresAt = now.AddDays(daysValid!.Value),
            };
    }

    public bool CanConnect(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    /// <summary>Takes effect with the next request. Revoking twice changes nothing.</summary>
    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;

    public Actor ToActor() => new(ActorType.AiAgent, Id, ResponsibleUserId);
}
