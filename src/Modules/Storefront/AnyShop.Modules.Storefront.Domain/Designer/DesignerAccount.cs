namespace AnyShop.Modules.Storefront.Domain.Designer;

/// <summary>The account at an AI provider that pays for the built-in designer. A shop has at most one.</summary>
public sealed class DesignerAccount
{
    private DesignerAccount()
    {
    }

    public Guid Id { get; private set; }
    public AiProvider Provider { get; private set; }

    /// <summary>Only for a provider that is not in the list.</summary>
    public string? Address { get; private set; }
    public string Model { get; private set; } = null!;

    /// <summary>The key, encrypted. Nothing gives it out again.</summary>
    public string KeyBox { get; private set; } = null!;

    /// <summary>How many wishes it does in a day, because every one costs money.</summary>
    public int MostPerDay { get; private set; }
    public Guid WorkerId { get; private set; }
    public DateTimeOffset ChangedAt { get; private set; }

    public static DesignerAccount Create(AiProvider provider, string? address, string model, string keyBox, int mostPerDay, Guid workerId, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(), Provider = provider, Address = address, Model = model, KeyBox = keyBox, MostPerDay = mostPerDay, WorkerId = workerId, ChangedAt = now,
    };
}

public enum AiProvider
{
    Anthropic,
    OpenAi,

    /// <summary>Every other one that speaks like OpenAI.</summary>
    Compatible,
}
