namespace AnyShop.Modules.Storefront.Domain.Designer;

/// <summary>An AI employee: a name, an account at a provider that pays for it, and how much it may do.</summary>
public sealed class DesignerAccount
{
    /// <summary>More would only make bills hard to follow.</summary>
    public const int MostInShop = 10;

    private DesignerAccount()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For people, and for the history: they see who did what.</summary>
    public string Name { get; private set; } = null!;

    /// <summary>What it is good at or how it works, in the words of the owner. The AI reads it before every wish.</summary>
    public string Style { get; private set; } = "";
    public string Provider { get; private set; } = null!;

    /// <summary>Only for a provider that is not in the list.</summary>
    public string? Address { get; private set; }
    public string Model { get; private set; } = null!;

    /// <summary>The key, encrypted. Nothing gives it out again.</summary>
    public string KeyBox { get; private set; } = null!;

    /// <summary>How many wishes it does in a day, because every one costs money.</summary>
    public int MostPerDay { get; private set; }
    public Guid WorkerId { get; private set; }

    /// <summary>On a break. It keeps its key and gets no wishes, until somebody calls it back.</summary>
    public bool IsPaused { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>A run with the values from before ends.</summary>
    public DateTimeOffset ChangedAt { get; private set; }

    public static DesignerAccount Create(Guid id, DateTimeOffset now) => new() { Id = id, CreatedAt = now };

    public void Change(string name, string style, string provider, string? address, string model, string keyBox, int mostPerDay, Guid workerId, DateTimeOffset now) =>
        (Name, Style, Provider, Address, Model, KeyBox, MostPerDay, WorkerId, ChangedAt) = (name, style, provider, address, model, keyBox, mostPerDay, workerId, now);

    public void Pause(bool isPaused, DateTimeOffset now) => (IsPaused, ChangedAt) = (isPaused, now);
}
